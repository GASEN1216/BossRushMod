// ============================================================================
// BestiaryNews.cs - 百兽志给日报头条和 NPC 闲聊的见闻（Z 包；计划 6.1「演出」、6.11、第 7 节「日报」）
// ============================================================================
// 只读：当天小计读 BestiaryLedger.Data，世界阶段读 StormSurgeState.FlippedNow（存档值，不跟开图快照），翻转日读
//   BestiaryLedger.SurgeFlipDay；不写任何存档，也不改日报存档。
// 天数口径：翻转日与巢穴主 / 稀有小计都按日报期号记（BestiaryLedger.ReportDay），日报读「昨天」与它的期号同一天。
// 日报头条：DailyReportContent.BuildHeadline 调 SurgeFlippedOn / YesterdayTally 选稿；稿子在那边写，这里只给事实。
// NPC 闲聊：NPCDialogueSystem.GetDialogue（叮当、羽织、常驻鸭子 NPC 的问候 / 闲聊）和阿稳的随机气泡各问一次 TryNpcLine。
//   翻转当天与次日：各人说一句岚潮见闻；之后：偶尔说一句地图上那几只 Boss 的传闻。只说见闻，不讲机制、不报数字。
//   口吻跟人设：叮当自称「叮当」；无声钟守不开口，只在铜牌上写字（DuckNpcs.json 的 sky_bellkeeper），也不传闲话；
//   常跑外勤的阿稳说亲眼见的，其余驻守的人只转述「听跑腿的说」。
// 每次都是现读现算，没有缓存，也没有订阅。全程 no-throw。
// Dev 构建另有三样给 F3 百兽志测试台（只改内存，关测试台还原；正式构建里不存在）：DevForceLine 让下一次问候必说
//   岚潮见闻 / 地图 Boss 传闻，DevFlippedToday 让日报按「岚潮在这一期翻转」出头条，DevLines 列出某人会说的全部见闻。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal static class BestiaryNews
    {
        /// <summary>阿稳没有好感配置，问见闻时用这个 id。</summary>
        internal const string CourierNpcId = "courier_awen";

        /// <summary>无声钟守（DuckNpcs.json）：不说话，只在铜牌上写字。</summary>
        internal const string BellkeeperNpcId = "sky_bellkeeper";

        /// <summary>翻转当天与次日，每次问候说岚潮见闻的机会。</summary>
        private const float SurgeLineChance = 0.6f;

        /// <summary>之后每次问候说一句地图 Boss 传闻的机会。</summary>
        private const float RumorLineChance = 0.25f;

        #region 日报

        /// <summary>岚潮是不是在这一期（日报期号）翻转的。</summary>
        internal static bool SurgeFlippedOn(int reportDay)
        {
#if BOSSRUSH_DEV
            if (DevFlippedToday) return reportDay >= 1;
#endif
            try { return reportDay >= 1 && StormSurgeState.FlippedNow && BestiaryLedger.SurgeFlipDay == reportDay; }
            catch (Exception) { return false; }
        }

        /// <summary>日报第 today 期读「昨天」的巢穴主 / 稀有击杀小计（击杀口径同 BestiaryLedger.CollectKill）。</summary>
        internal static void YesterdayTally(int today, out int lair, out int rare)
        {
            lair = 0;
            rare = 0;
            try { BestiaryLedgerRules.YesterdayTally(BestiaryLedger.Data, today, out lair, out rare); }
            catch (Exception) { lair = 0; rare = 0; }
        }

        #endregion

        #region NPC 闲聊

        /// <summary>这位 NPC 这次要不要说一句百兽志见闻；不说返回 null。</summary>
        internal static string TryNpcLine(string npcId)
        {
            try
            {
#if BOSSRUSH_DEV
                if (DevForceLine == 1) return SurgeLine(npcId);
                if (DevForceLine == 2) return RumorLine(npcId);
#endif
                if (!StormSurgeState.FlippedNow) return null;

                int today = BestiaryLedger.ReportDay();
                int flipDay = BestiaryLedger.SurgeFlipDay;
                bool freshSurge = today >= 1 && flipDay >= 1 && today >= flipDay && today - flipDay <= 1;
                if (freshSurge)
                {
                    return UnityEngine.Random.value < SurgeLineChance ? SurgeLine(npcId) : null;
                }
                string milestone = TryMilestoneLine(npcId);
                if (milestone != null && UnityEngine.Random.value < 0.38f) return milestone;
                return UnityEngine.Random.value < RumorLineChance ? RumorLine(npcId) : null;
            }
            catch (Exception) { return null; }
        }

        private static string TryMilestoneLine(string npcId)
        {
            int beaten = StormEnvoyHost.Beaten();
            bool allEnvoys = (beaten & StormEnvoyRules.AllBeaten) == StormEnvoyRules.AllBeaten;
            bool lordDone = (beaten & StormEnvoyRules.LordBeaten) != 0;
            bool anchorDone = (beaten & (1 << (int)StormEnvoyKind.Anchor)) != 0;

            if (npcId == BellkeeperNpcId)
            {
                return lordDone
                    ? L10n.T("（他望向北面晴空，在铜牌上写了两个字：风平。）",
                        "(He looks toward the clear northern sky and writes two words on his brass plate: Wind calm.)")
                    : null;
            }
            if (npcId == TidegateZhabo.BlueprintId)
            {
                if (!anchorDone)
                    return L10n.T("风眼扫过码头那阵，水底下老有铁链响。那具老锚要是借风立起来了，别忘了上头老吊机那根钩子——砸下去能叫它吃个大亏。",
                        "Ever since the wind-eye hit the wharf, chains rattle beneath the water. If that old anchor stands up, remember the crane overhead—a dropped load knocks it flat.");
                if (!lordDone)
                    return L10n.T("水底下的铁链总算消停了，可闸门外的风还一个劲往北拽。",
                        "The chains below finally stopped rattling, yet the wind outside the sluice keeps pulling north.");
                return L10n.T("闸口的水今儿真稳，好久没见它这么平过了。",
                    "The water by the sluice is calm today. Haven't seen it lie this flat in a long while.");
            }
            if (npcId == GoblinAffinityConfig.NPC_ID)
            {
                if (ItemUtilities.GetItemCount(BossRushItemIds.Zheyue) > 0)
                    return L10n.T("那把折月顺不顺手？叮当敲的时候没敢磨掉金线，收剑可得抓稳喽！",
                        "How does Moonfold feel in your hand? Dingdang didn't dare grind off that gold line—hold tight when you sheathe it!");
                if (lordDone)
                    return L10n.T("外头的风安静啦！你要是捡着带雷的龙脊，快拿来给叮当开开眼，炉子一直热着呢！",
                        "The wind outside went quiet! If you find a thunder-humming length of dragon spine, show Dingdang—the forge is still hot!");
                if (allEnvoys)
                    return L10n.T("三处信物凑齐啦？叮当听跑腿的说北边坝顶起了一根大风柱，锤子都跟着嗡嗡震！",
                        "Got all three keepsakes? Runners say a giant wind column stands over the northern dam—even Dingdang's hammer is humming!");
                return null;
            }
            if (npcId == CourierNpcId)
            {
                if (lordDone)
                    return L10n.T("北边望月川上头的黑云散干净了，昨晚送件我头一回瞧见真月亮。",
                        "The black clouds over Moonwatch cleared right up. First time I've seen the real moon on a night route.");
                if (allEnvoys)
                    return L10n.T("三处旧地的风全往北卷，我在路口老远就瞧见望月川那边立起一道通天风柱。",
                        "Winds from all three old sites are dragging north. I saw a column rising right over Moonwatch from miles off.");
                return null;
            }
            if (npcId == NurseAffinityConfig.NPC_ID)
            {
                if (lordDone)
                    return L10n.T("今天回来的伤员身上没那股焦风味了，药房终于能开窗透口气。",
                        "Nobody brought in today smells of burnt gale. I can finally crack the infirmary window.");
                if (allEnvoys)
                    return L10n.T("听说望月川那头起风柱了，要去的话多带两卷绷带。",
                        "Word is a wind column rose at Moonwatch. Pack an extra bandage or two if you head up.");
                return null;
            }
            return null;
        }

#if BOSSRUSH_DEV
        internal static string DevSurgeLine(string npcId) { return SurgeLine(npcId); }
#endif

        private static string SurgeLine(string npcId)
        {
            switch (npcId)
            {
                case GoblinAffinityConfig.NPC_ID:
                    return L10n.T("外头的雷打了一宿，叮当的砧子跟着嗡嗡响，锤子都差点脱手！",
                        "Thunder rolled all night out there. Dingdang's anvil hummed along, and the hammer nearly slipped!");
                case NurseAffinityConfig.NPC_ID:
                    return L10n.T("今天送来的伤员身上都有股焦味。外面的云，颜色不对。",
                        "Everyone brought in today smells scorched. The clouds out there are the wrong color.");
                case CourierNpcId:
                    return L10n.T("风暴区那边的云漫过来了，我送件绕了三条路。",
                        "The Storm Zone clouds are spreading. I had to take three detours on my route.");
                case BellkeeperNpcId:
                    return L10n.T("（他望着天边翻涌的灰云，在铜牌上写：风要来了。）",
                        "(He watches the grey clouds churning on the horizon, then writes on his brass plate: The wind is coming.)");
                case "tidegate_zhabo":
                    return L10n.T("潮声闷得发沉，闸房的铁窗都在抖。这风头跟往年风暴不一样。",
                        "Tide sounds thick and heavy—iron shutters in the sluice house are rattling. This squall's not like normal years.");
                case "sky_qinghe":
                    return L10n.T("风带着焦土味儿往田里压，我刚把菜苗用草席罩严实。",
                        "Wind smells of scorched earth pushing over the fields. Just pinned straw mats over the sprouts.");
                case "sky_weibai":
                    return L10n.T("半夜里东西两串风铃自己撞成一片，根本不是平日的调子。",
                        "Both chime strings started clattering on their own past midnight—nowhere near the usual note.");
                case "sky_fuzhou":
                    return L10n.T("云脚沉得擦着船桅了，我把每条缆绳都多打了道双扣。",
                        "Cloud bottoms are brushing the masts. Tied an extra half-hitch on every mooring line.");
                case "sky_miantai":
                    return L10n.T("阴干架上的云苔全返潮了，外头的风里带着股说不清的腥焦味。",
                        "Every tray of cloudmoss turned damp overnight. There's a strange burnt tang in the wind.");
                case "sky_zheling":
                    return L10n.T("旧航路那头的天幕暗得发青，这阵子出门把退路看清些。",
                        "Sky past the old route's gone bruised blue-black. Mind your way back if you head out.");
                default:
                    return L10n.T("天边那团云，一天比一天近。",
                        "That cloud on the horizon gets closer every day.");
            }
        }

        /// <summary>
        /// 地图上那几只 Boss 的传闻（计划 6.11）：龙皇的那句要先在地图里打倒过龙裔才说。
        /// 阿稳跑外勤，说亲眼见的；叮当用自称转述；钟守不传闲话；其余驻守的人转述「听跑腿的说」。
        /// </summary>
        private static string RumorLine(string npcId)
        {
            if (npcId == BellkeeperNpcId) return null;

            bool dragonKing = false;
            try
            {
                BestiarySaveData d = BestiaryLedger.Data;
                dragonKing = d != null && d.DescendantSlainInMap;
            }
            catch (Exception) { dragonKing = false; }

            int pick = DialogueLinePicker.PickIndex("bestiary:rumor:" + npcId, dragonKing ? 3 : 2);
            return RumorLine(npcId, pick >= 0 ? pick : 0);
        }

        /// <summary>第 pick 句传闻：0 零号区火光，1 农场镇麦田的歌声，2 风暴区云里的吼声（要先打倒过龙裔）。</summary>
        private static string RumorLine(string npcId, int pick)
        {
            if (npcId == CourierNpcId)
            {
                if (pick == 0)
                    return L10n.T("零号区洞口外头老有火光，草皮都烧黑了一片。",
                        "There's always firelight outside the Ground Zero cave. The grass there is scorched black.");
                if (pick == 1)
                    return L10n.T("农场镇那片麦田，半夜别去。我听见里头有人唱歌，不像人唱的。",
                        "Stay out of the Farm Town wheat at night. I heard someone singing in there, and it didn't sound like one of us.");
                return L10n.T("风暴区的云里有东西在吼，比雷还响。",
                    "Something in the Storm Zone clouds roars louder than the thunder.");
            }
            if (npcId == GoblinAffinityConfig.NPC_ID)
            {
                if (pick == 0)
                    return L10n.T("跑腿的说零号区洞口外头老有火光，草皮都烧黑了。叮当才不去！",
                        "The runners say there's always firelight outside the Ground Zero cave, grass burnt black. Dingdang isn't going!");
                if (pick == 1)
                    return L10n.T("听说农场镇的麦田半夜有人唱歌，不像人唱的……叮当今晚不关灯了。",
                        "They say something sings in the Farm Town wheat at night, and not a person... Dingdang's keeping the lamp on tonight.");
                return L10n.T("风暴区的云里有东西在吼，叮当的砧子都跟着嗡嗡响！",
                    "Something in the Storm Zone clouds is roaring. Even Dingdang's anvil hums along!");
            }
            if (npcId == NurseAffinityConfig.NPC_ID)
            {
                if (pick == 0)
                    return L10n.T("零号区那边回来的伤员袖口总带焦痕，烫伤膏快见底了。",
                        "Runners back from Ground Zero keep coming in with scorched cuffs. My burn salve's running low.");
                if (pick == 1)
                    return L10n.T("好几个夜里去农场镇的人回来都说耳边有歌声，睡不着找我要安神药。",
                        "Folks coming back from Farm Town at night swear they heard singing—keep asking me for sleeping drops.");
                return L10n.T("风暴区那头传回来的吼声震得药瓶都嗡响，少往那儿凑。",
                    "That roar out of the Storm Zone rattles the glass vials. Keep clear of it.");
            }
            if (npcId == "tidegate_zhabo")
            {
                if (pick == 0)
                    return L10n.T("跑水的说零号区洞口半夜红通通的，跟烧窑似的，别凑近。",
                        "Boatmen say the Ground Zero cave glows red like a kiln after dark. Stay clear.");
                if (pick == 1)
                    return L10n.T("夜潮安静的时候，连我这闸房都能顺风听见远方麦田里有人哼调子，邪门。",
                        "On a dead-calm tide you can almost catch singing from the wheat fields over the water. Gives me the creeps.");
                return L10n.T("风暴区云层里那一声闷吼，震得我潮尺上的水纹都乱跳。",
                        "That low roar in the Storm Zone clouds sends ripples jumping right up my tide staff.");
            }
            if (npcId == "sky_qinghe")
            {
                if (pick == 0)
                    return L10n.T("听跑船的说零号区洞口烤得寸草不生……还好咱这片菜畦在云上。",
                        "Boatmen say Ground Zero's cave scorched the grass black... glad our garden sits up in the clouds.");
                if (pick == 1)
                    return L10n.T("农场镇麦田里半夜有歌声？听着怪瘆人的，你晚上出门早点回来。",
                        "Singing in the Farm Town wheat at night? Gives me chills—come home before dark.");
                return L10n.T("云层深处那声吼连田埂都在轻抖，菜筐差点没滚下坡。",
                    "That roar from the deep clouds shook the ridge—nearly rolled a basket down the slope.");
            }
            if (npcId == "sky_weibai")
            {
                if (pick == 0)
                    return L10n.T("信鸽带回来的纸条写着零号区洞口冒火光，边角都烤黄了。",
                        "Pigeon notes say Ground Zero's cave glows with fire—the margins came back singed.");
                if (pick == 1)
                    return L10n.T("农场镇麦田半夜的歌谣，听说调子比走音的风铃还让人发毛。",
                        "Heard the midnight song in Farm Town's wheat sounds creepier than an out-of-tune chime.");
                return L10n.T("风暴区吼的那一嗓子，隔着这么远都把我那串铜铃震嗡了。",
                    "That bellow out of the Storm Zone set my whole chime rack humming from miles away.");
            }
            if (npcId == "sky_fuzhou")
            {
                if (pick == 0)
                    return L10n.T("跑腿的说零号区洞口火光不灭，那种地方，船靠都不该靠。",
                        "Runners say the fire at Ground Zero's cave never goes out. Not a shore any boat should touch.");
                if (pick == 1)
                    return L10n.T("听过水手提农场镇夜里的歌声，顺风飘过来，听久了人会走神。",
                        "Sailors mention singing over Farm Town's wheat at night. Carries on the wind and steals your focus.");
                return L10n.T("云里头那东西吼一声，比雾笛还穿透人心，远着些走。",
                    "That thing howling inside the clouds carries sharper than a foghorn. Give it wide berth.");
            }
            if (npcId == "sky_miantai")
            {
                if (pick == 0)
                    return L10n.T("零号区洞口烧出的火，我这儿可治不了焦透的伤。少去。",
                        "Whatever burns at Ground Zero's cave, I can't fix charred bone. Stay away.");
                if (pick == 1)
                    return L10n.T("听说农场镇麦田那阵歌声能让人恍惚……要真听见了，捂住耳朵撤。",
                        "Word is the singing in Farm Town's wheat dulls your wits. Plug your ears and pull back if you hear it.");
                return L10n.T("风暴区传来的那股震动，药臼里的粉都被震散了一半。",
                    "That tremor from the Storm Zone shook half the powder out of my mortar.");
            }
            if (npcId == "sky_zheling")
            {
                if (pick == 0)
                    return L10n.T("零号区洞口的火光不正常，守路人的直觉让我劝你绕道。",
                        "Fire outside Ground Zero's cave isn't natural. My instincts say take another lane.");
                if (pick == 1)
                    return L10n.T("麦田夜里若响起歌声，别回头找源头，稳着步子退出来。",
                        "If singing starts in the wheat at night, don't look for the source—just walk back out steady.");
                return L10n.T("云里有庞然大物在咆哮。真撞上了，留足退路再拔刀。",
                    "Something massive roars in those clouds. Leave yourself an exit before you draw steel.");
            }
            if (pick == 0)
                return L10n.T("听跑腿的说，零号区洞口外头老有火光，草皮都烧黑了一片。",
                    "The runners say there's always firelight outside the Ground Zero cave. The grass there is scorched black.");
            if (pick == 1)
                return L10n.T("听跑腿的说，农场镇那片麦田半夜有人唱歌，不像人唱的。",
                    "The runners say something sings in the Farm Town wheat at night, and it doesn't sound like one of us.");
            return L10n.T("听跑腿的说，风暴区的云里有东西在吼，比雷还响。",
                "The runners say something in the Storm Zone clouds roars louder than the thunder.");
        }

        #endregion

#if BOSSRUSH_DEV
        #region F3 百兽志测试台

        /// <summary>0 照常；1 下一次问候必说岚潮见闻；2 必说地图 Boss 传闻（只改内存）。</summary>
        internal static int DevForceLine;

        /// <summary>日报按「岚潮在这一期翻转」出头条（只改内存，不碰日报与百兽志存档）。</summary>
        internal static bool DevFlippedToday;

        /// <summary>这位 NPC 会说的全部见闻：岚潮一句，传闻三句（钟守不传闲话，只有岚潮那一句）。</summary>
        internal static List<string> DevLines(string npcId)
        {
            var lines = new List<string> { SurgeLine(npcId) };
            if (npcId != BellkeeperNpcId)
                for (int pick = 0; pick < 3; pick++) lines.Add(RumorLine(npcId, pick));
            return lines;
        }

        #endregion
#endif
    }
}
