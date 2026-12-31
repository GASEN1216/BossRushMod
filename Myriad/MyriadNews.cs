using System;

namespace BossRush
{
    /// <summary>局外见闻只读取已装配的地图和当前槽。日报沿用期号抽稿，不借用鼓谱随机流。</summary>
    internal static class MyriadNews
    {
        private static bool Available()
        {
            return MyriadRaidScene.Enabled && BossRushPacks.IsOn(BossRushPackIds.Myriad) &&
                MyriadRuntimeModule.Persistence != null && MyriadRaidScene.HasAssets();
        }

        internal static MyriadStoryData Story()
        {
            try
            {
                if (!Available() || !MyriadRuntimeModule.Persistence.Writable) return null;
                return MyriadRuntimeModule.Persistence.Load();
            }
            catch (Exception) { return null; }
        }

        // 当前结局决定基地气氛，历史结局位只留作纪念。三阶段的声光和日报共用这一道门。
        internal static int HauntStage(MyriadStoryData state)
        {
            if (state == null || state.Ending != 1 || !state.Haunted) return 0;
            return state.PostRestVisits == 0 ? 1 : state.PostRestVisits == 1 ? 2 : 3;
        }

        internal static string TryNpcLine(string npcId)
        {
            if (npcId!=BestiaryNews.CourierNpcId && npcId!=GoblinAffinityConfig.NPC_ID &&
                npcId!=NurseAffinityConfig.NPC_ID && npcId!="tidegate_zhabo" && npcId!=BestiaryNews.BellkeeperNpcId)
                return null;
            if (MyriadRuntimeModule.Persistence==null) return null;
            var state=Story();
            if (state==null) return null;
            int stage = HauntStage(state);
            if (stage == 1 && npcId == BestiaryNews.CourierNpcId)
                return UnityEngine.Random.value < .2f ? MyriadLines.Text("HAUNT.awen_1") : null;
            if (stage >= 2 && UnityEngine.Random.value < .55f)
            {
                // 第三趟黄先生已经站在纸门边，街坊的话里才带上他。
                bool huang = stage > 2;
                if (npcId==BestiaryNews.CourierNpcId) return MyriadLines.Text(huang ? "HAUNT.awen_3" : "M1.stage2_b");
                if (npcId==GoblinAffinityConfig.NPC_ID) return MyriadLines.Text("HAUNT.ding");
                if (npcId==NurseAffinityConfig.NPC_ID) return MyriadLines.Text(huang ? "HAUNT.nurse_3" : "HAUNT.nurse_2");
                if (npcId=="tidegate_zhabo") return MyriadLines.Text(huang ? "HAUNT.zhabo_3" : "HAUNT.zhabo_2");
                return MyriadLines.Text(huang ? "HAUNT.bell_3" : "HAUNT.bell_2");
            }
            if (UnityEngine.Random.value>=.2f) return null;
            if (!state.Arrived) return npcId==BestiaryNews.CourierNpcId ? L10n.T("大厅那面墙，昨晚有人学我声音喊开门。我贴上去敲了两下，里头安静了，可我的鞋印少了一只。", "Last night something inside that hall wall called out in my own voice. I knocked back. It went quiet, and one of my footprints vanished.") : null;
            if (npcId==BestiaryNews.CourierNpcId) return L10n.T("秋娘寄了封信叫我明天送，邮戳写着后天。里头就一句：「这回怎么有两个你来退房？」", "Qiu sent a letter for tomorrow postmarked the day after. Just one line inside: \"How did two of you check out this time?\"");
            if (npcId==GoblinAffinityConfig.NPC_ID) return L10n.T("老炉送了叮当一颗钉子！叮当拿小锤敲半天，听着里头居然有人学他喊疼。", "Old Lu mailed Dingdang a nail! Dingdang tapped it all morning and swore somebody inside yelled ouch in his own voice.");
            if (npcId==NurseAffinityConfig.NPC_ID) return L10n.T("陈三味托我寄批小勺，说这回那个你口小，灌药容易漏出缝里去。", "Chen Sanwei asked for tiny spoons. Said the latest you leaks medicine right out the seams.");
            if (npcId=="tidegate_zhabo") return L10n.T("灯婆问我潮水退了以后，被淹死的影子会不会漂上岸？你说叫老头子怎么答！", "Granny Lantern asked if drowned shadows wash ashore when the tide drops. What is an old man supposed to say to that?");
            return L10n.T("（他在铜牌上慢慢刻了几个字：小雀的鸟飞过来，用我从前的嗓子喊了声关灯。）", "(He scratches slowly on his brass plate: Que's bird flew over and yelled lights out, in the voice I used to have.)");
        }

        internal static bool TryHeadline(long seed, int reportedDay, DailyReportIssue issue)
        {
            if (MyriadRuntimeModule.Persistence==null) return false;
            var state=Story();
            int stage = HauntStage(state);
            if (stage >= 2 && ModeHSeedStream.Create(seed,"bossrush_myriad_haunt",reportedDay).NextInt(3)==0)
            {
                issue.Headline=MyriadLines.Text("HAUNT.title");
                issue.HeadlineBody=MyriadLines.Text(stage == 2 ? "HAUNT.body_2" : "HAUNT.body_3");
                return true;
            }
            var stream=ModeHSeedStream.Create(seed,"bossrush_myriad_news",reportedDay);
            if (stream.NextInt(4)!=0) return false;
            try { if (!Available()) return false; }
            catch (Exception) { return false; }
            // 撕缝后基地恢复平静，保留楼内五条报道，跳过大厅墙内的应答。
            switch (state != null && state.Ending == 2 ? 1 + stream.NextInt(5) : stream.NextInt(6))
            {
                case 0:
                    issue.Headline=L10n.T("墙里有人喊开门", "Someone Calls Inside the Wall");
                    issue.HeadlineBody=L10n.T("昨夜大厅有人敲墙问好。墙里用他自己的嗓子回了一句：「你先出来。」", "Someone knocked a greeting on the hall wall last night. His own voice answered back: \"You first.\"");
                    return true;
                case 1:
                    issue.Headline=L10n.T("一个客人，两趟退房", "One Guest, Two Checkouts");
                    issue.HeadlineBody=L10n.T("同一扇门连着走出两个穿同一身甲的人。前一个没回头，后一个笑嘻嘻问路。", "Two identical figures walked out of the same door in a row. The first kept walking. The second asked for directions, grinning.");
                    return true;
                case 2:
                    issue.Headline=L10n.T("寻一床蓝花被", "Missing Blue Quilt");
                    issue.HeadlineBody=L10n.T("失主请檐上各家帮着看看。被子四角绣着小鸭，里头裹着个不眨眼的你。", "Keep an eye on the rooftops. Ducks stitched on every corner, and a version of you inside who forgets to blink.");
                    return true;
                case 3:
                    issue.Headline=L10n.T("一文钱砸了两回头", "One Coin, Two Bumps");
                    issue.HeadlineBody=L10n.T("井底掉下来一文带牙印的铜钱。捡起来一看，上面刻着捡钱人明天的日期。", "A tooth-marked coin rained down the shaft. Flip it over and it carries tomorrow's date for whoever picks it up.");
                    return true;
                case 4:
                    issue.Headline=L10n.T("后排坐满了脸", "Full House in the Back");
                    issue.HeadlineBody=L10n.T("昨晚戏台开唱，幕后挤得水泄不通。掀开帘子一瞧，四十七张脸全长一个样。", "Packed solid behind the stage screen last night. Peeked around the curtain and all forty-seven faces were identical.");
                    return true;
                case 5:
                    issue.Headline=L10n.T("失物招领：你自己", "Lost and Found: Yourself");
                    issue.HeadlineBody=L10n.T("私塾黑板正面写满招领半截粉笔。背面新添一行小字：丢了名字的，请去矮门领。", "The front of the school slate is full of chalk notices. The back just added: lost your name? Claim it behind the low door.");
                    return true;
                default: return false;
            }
        }
    }
}
