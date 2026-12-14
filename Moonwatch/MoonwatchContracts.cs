using System.Collections.Generic;

namespace BossRush
{
    internal static class MoonwatchContracts
    {
        internal const int Start = 590300;
        internal const int Count = 17;
        internal static readonly string[] Residents =
        {
            "huishu", "shibo", "xiaoye", "shanhuolang", "zhaoer", "sunpo", "xiaoyouchai", "shuoshu", "laobanniang", "laodaoyou", "laoguance", "laodian"
        };

        internal static int Index(NpcQuestFact fact)
        {
            int index = (int)fact - (int)NpcQuestFact.MoonwatchSide;
            return index >= 0 && index < Count ? index : -1;
        }

        internal static void Append(List<NpcQuestDef> entries)
        {
            Side(entries, 590300, 0, 881, "不许拆的麻袋", "Keep It Tied",
                "灰鼠让你把一只扎得死紧的麻袋原样送到老街当铺，交代路上不许拆开看。",
                "Grey Rat wants a tightly knotted sack delivered to the Old Street pawnshop unopened.",
                "把扎口麻袋原样送到老街当铺",
                "Take the tied sack to the Old Street pawnshop unopened",
                "帮我跑一趟腿？把这只麻袋原样拎到老街当铺门前交掉。别手痒解绳子，里头装的什么你不用打听。",
                "Run an errand? Haul this sack straight to the Old Street pawnshop and leave it as it is. Keep your fingers off the knot — what's inside is none of your business.",
                "……好，结一点没动。头一回只装了半块沾窑灰的砖头试你手稳不稳——朝奉那边的真货都是林场下来的整张皮子，手痒嘴碎的，老街当铺这碗饭吃不得。",
                "...Good. Knot hasn't been touched. First run's only half a kiln-ash brick to test your nerve — Pawnbroker's real lots are whole hides down from the forest pens, and itchy fingers don't keep bread on Old Street.");
            Side(entries, 590301, 1, 47, "徒弟的饭盒", "An Apprentice's Lunch",
                "石伯想请你把一只擦得锃亮的旧铝饭盒放进测月站宿舍楼的三号柜。",
                "Uncle Shi asks you to place a polished aluminum lunch tin inside locker three at the Lunar Survey Station dorm.",
                "把铝饭盒放进测月站宿舍楼的三号柜",
                "Leave the lunch tin in locker three at the observatory dorm",
                "我当年手把手带出来的徒弟，如今在东山测月站当卫队，跟咱们水泥厂早各走各路了。你顺路把这只铝饭盒搁进测月站宿舍三号柜，别露面，也别说是石伯叫送的。",
                "An apprentice I raised by hand serves as a guard up at the Lunar Survey Station now — our plant and East Hill went separate ways years ago. Drop this lunch tin in dorm locker three when you pass by; don't let him see you, and don't say Uncle Shi sent it.",
                "放好了？嘴严点，三号柜里还有他擦得发亮的筷子吧……唉，穿了卫队的皮，也还认这口热饭。盒盖内沿还刻着他进厂头一年的号呢。",
                "Left it there? Keep quiet about it — I bet his clean chopsticks are still sitting in locker three... Even in a guard's vest, he hasn't forgotten a warm meal. His first-year apprentice number is still scratched inside the lid.");
            Side(entries, 590302, 1, 31, "最后一窑", "The Last Firing",
                "到水泥厂化验室和老中控室找齐三张当年赶工时期的旧生产记录，带给石伯。",
                "Collect three old shift production logs from the cement plant lab and old control room for Uncle Shi.",
                "到化验室和老中控室找齐三张旧生产记录",
                "Find three production sheets in the lab and the old control room",
                "都说三号窑连烧四十一天是为了给望月坝补险工。你去化验室和老中控室替我把那几天的旧配料单找齐，老汉我想再亲眼对一遍数。",
                "Everyone claims Kiln Three burned forty-one days straight for emergency dam repairs. Gather the old batch logs from the lab and control room for me — this old hand wants to check the numbers one more time.",
                "……你瞧这三张单子尾页：大半高标号熟料，竟全拿去给七号摄制组浇「月宫」布景底座了。白白烧塌三座窑、呛坏半厂人的肺，就换来一句没兑现的片尾字幕。",
                "...Look at the bottom line of all three sheets: most of that high-grade clinker went into casting Film Unit Seven's Moon Palace set foundations. Burned three kilns ragged and ruined half the crew's lungs, all for a credit line that never aired.");
            Side(entries, 590303, 2, 16, "档案卡", "Index Cards",
                "小叶托你从林场兽栏门上取回三张失散的兽栏档案卡。",
                "Xiaoye asks you to recover three pen index cards from the Forest Farm pens.",
                "从兽栏门上取回三张档案卡",
                "Collect three index cards from the pen gates",
                "风把几号栏门口夹的牛皮档案卡吹乱了。要是有空过林场兽栏，顺手帮我揭三张带回来，里头记着它们的来路。",
                "Wind tore a few manila index cards loose around the pen gates. If you swing past the forest pens, pull three off the doors for me — every note on where they came from is on those slips.",
                "……你瞧，三张卡上的脚印对上了：一道来自零号区草坡，一道沾着仓口机油，还有一道拖着黑沼的腐泥——风暴之后，望月坝把全山的活物都挤进林场了。",
                "...See? Three cards, three sets of tracks: Ground Zero grass, warehouse grease, and dark marsh silt. Since the storm, Moonwatch Dam has been funneling everything alive in the hills straight into our woods.");
            Side(entries, 590304, 2, BestiaryItemIds.Material(3, BestiaryItemIds.MaterialCommon), "六号重栏", "Pen 6",
                "小叶不忍六号重栏里那头大兽关在铁门里，求你打开栏门放它回林子。",
                "Xiaoye cannot bear leaving the big beast locked in Pen 6 and asks you to release it safely back to the woods.",
                "打开六号重栏的门，让里面关着的兽活着回林子",
                "Open Pen 6 and let the beast inside return to the woods alive",
                "六号重栏里还关着一头大个儿，原本早该签字放归的，可「帮忙的人」锁死铁门就不露面了……行行好，帮我把六号栏打开，别伤着它。",
                "There's still a big one locked inside Pen 6. It was cleared for release ages ago, till the folks 'here to help' bolted the steel gate and vanished... Do me a favor, open Pen 6 without hurting it.",
                "……走远了吧？刚才听见灌木丛响了两声，就不闹了。当年老站长要是还守着这几扇门，压根轮不到套索在这儿挂牌贩肉。",
                "...It got clean away, didn't it? Heard the brush rustle twice, then quiet. If the old keeper were still watching these gates, Lasso would never have hung price tags on them.");
            Side(entries, 590305, 3, 70, "药钱", "The Medicine Bill",
                "山货郎托你把一袋零碎银钱送到老街孙婆手里，了结一桩陈年药账。",
                "Hill Peddler asks you to carry a coin pouch to Granny Sun at Old Street to settle an old medicine debt.",
                "把钱袋交到老街集市孙婆手里",
                "Deliver the purse to Granny Sun at Old Street market",
                "山里草药贵，我老娘当年拖欠了老街孙婆好几副风湿膏，一直抹不开面子亲自递钱。这袋子点数刚好，劳你替我搁她摊上。",
                "Mountain herbs cost real silver. Years back my ma owed Granny Sun at Old Street for poultices, and I've been too ashamed to face her empty-handed. Counted it twice — set this pouch on her counter for me.",
                "孙婆真收下了？……怪了，她还托人捎话叫我下回别拎铜板、直接去喝姜茶——老婆子账本早把老娘那一页撕了，是我自己心里放不下。",
                "Granny Sun actually took it? ...Funny, she sent word not to haul coins next time, just drop by for ginger tea — she tore my ma's page out of her ledger years ago; I'm the only one who couldn't let it go.");
            Side(entries, 590306, 4, 140, "进货", "Restocking",
                "去水泥厂磅房或守备营废墟找回两只没进水的弹药箱，交给赵二。",
                "Fetch two dry ammo crates from the cement plant weighhouse or guard camp ruins for Zhao Er.",
                "从水泥厂磅房或守备营找来两只弹药箱",
                "Fetch two ammo crates from the weighhouse or the guard camp",
                "镇上天天闹风声，老街墙角这几个货架早快空了！水泥厂磅房和守备营还有两箱没受潮的存货，你给弄回来，价钱按市面折算。",
                "Rumors keep flying and my corner shelves are bare! There are still two dry ammo crates stashed in the plant weighhouse and guard camp. Haul them back and I'll tally your cut fair.",
                "都没进水，铜壳还亮堂着！你瞧瞧底印——全是守备队去年领的防汛配额，赵二我只经手卖散客，可不敢问坐地虎怎么收进来的。",
                "Dry as bone, brass still shining! Look at the bottom stamps — last year's flood-defense issue from the dam guards. I only retail it by the box; I never ask how the bosses clear it.");
            Side(entries, 590307, 5, 16, "旧药箱", "The Old Medicine Chest",
                "把林场兽医室药柜里一只上着铜锁的旧药箱带回给孙婆。",
                "Recover the brass-locked medicine chest from the forestry vet clinic cabinet for Granny Sun.",
                "把林场兽医室药柜里的旧药箱带回来",
                "Bring back the old medicine chest from the forestry vet clinic",
                "我当家那口子年轻时先在林场管牲口，后来才落脚老街看人头疼脑热。林场兽医室柜子里还丢着他那只旧药箱，替老婆子取回来吧。",
                "My late husband tended forest beasts before he ever settled on Old Street to treat folks' fevers. His old medicine chest is still tucked inside the forestry clinic cupboard — fetch it home for me.",
                "还是那把磨秃齿的黄铜锁，连合页响的音儿都没变……当年他说兽栏那儿人手缺，走前头一天还拧着这箱子往山里去呢。",
                "Same worn brass lock, same creak in the hinge... The day before he passed, he was still lugging this box up toward the pens when they ran short of hands.");
            Side(entries, 590308, 5, 0, "老方子", "The Old Prescription",
                "去卫生所翻找一本蓝皮手写药方，带回老街交给孙婆。",
                "Recover the blue handwritten prescription notebook from the clinic for Granny Sun.",
                "在卫生所找回那本手写的方子",
                "Find the handwritten prescriptions at the clinic",
                "药箱回来了，可里头单方本子没在一块儿。八成还压在山那边卫生所的桌肚里，替我去拿回来，好些配伍年轻人照着抓不会错。",
                "The chest is back, though his notebook wasn't inside. Likely still lying under the desk at the clinic across the ridge — bring it back so the young ones can mix doses without guessing.",
                "这笔迹老眼昏花我也认得……最后两页写着镇上迁下来头一年发大水，全街二十多户抢伤寒药，他一分银钱都没写进欠账栏。",
                "I know his hand even with eyes this dim... The last two pages are from the first flood year after resettlement — twenty-odd households needed fever draughts, and he wrote every ounce down with zeroes in the price column.");
            Side(entries, 590309, 6, 0, "没寄出的信", "Unsent Letters",
                "集齐三封多年没投出的老家书，顺手放进移民纪念碑旁的邮筒。",
                "Gather three long-delayed letters and drop them into the mailbox beside the settlers' memorial.",
                "找齐三封老信，投进移民纪念碑旁的邮筒",
                "Post three old letters in the box by the settlers' memorial",
                "那年发水迁新街，好多信邮戳都盖上了却没能赶上那班船。你在老街屋檐下帮我拾齐三封老信，放进移民纪念碑旁那个绿色旧邮筒吧。",
                "Back when the flood forced Old Street to relocate, stacks of stamped letters missed the last boat. Gather three of those old letters around the street and drop them in the green mailbox by the settlers' memorial.",
                "……其实那个绿色邮筒早在十年前就停了清箱，收信的人早搬散在下游两岸，多半也不在这一带了。可我总觉得——信投进箱口那一声脆响，才算替写信的人了了一桩牵挂。",
                "...Truth is, nobody has emptied that green box in ten years, and the folks on those envelopes scattered down the river ages ago. Still, there's something about hearing an envelope drop through the slot — like the writer can finally stop waiting.");
            Side(entries, 590310, 6, 0, "加急", "Express Delivery",
                "把一只包着厚牛皮纸的加急包裹交给测月站宿舍楼里的老观测员。",
                "Deliver the heavy kraft-wrapped express parcel to the Old Observer in the Lunar Survey Station dorm.",
                "把包裹交给测月站宿舍楼里的老观测员",
                "Deliver the parcel to the Old Observer in the dormitory",
                "东山测月站来了一个加急件，点名交宿舍里那位老观测员——可站门口天天鸣哨封路，我背着邮袋根本进不去！你脚程快，顺路帮我递过去。",
                "Got an express parcel addressed straight to the Old Observer at the Lunar Survey Station dorm — except the gate guards blow whistles the second my mailbag comes up the slope! You move faster; take it across for me.",
                "收据签上啦？下回寄信邮资算我的！顺便一说，里头摇起来咣当响的不是经纬仪零件……是一罐早就停产了的老式薄荷润喉糖。",
                "Signed the slip, did he? Next postage is on me! Between you and me, what rattled inside wasn't observatory brass... it was a tin of discontinued peppermint lozenges.");
            Side(entries, 590311, 7, 0, "书接上回", "Where We Left Off",
                "去坝史馆纪念品商店找老板娘，取回说书先生落下的一半话本。",
                "Retrieve the half-finished storybook left with the Shopkeeper at the Dam Museum souvenir shop.",
                "去纪念品商店，找老板娘取回半本话本",
                "Retrieve the half-finished storybook from the souvenir shopkeeper",
                "茶馆坐地虎天天催着敲醒木，可我那下半册《明月镇江录》前几天忘在坝史馆纪念品铺子里了！你去一趟铺子，替我从老板娘手头取回来。",
                "That bully in the teahouse keeps banging on my table for the next reel, and I left the second half of my storybook at the Dam Museum gift shop! Go fetch it from the shopkeeper there for me.",
                "拿回来啦？……嘿，你瞧里头那张干枫叶书签——那不是外人夹的，纪念品铺子里那个老板娘，就是我打小娇惯出来的亲闺女。老头子嘴笨，天天守着戏台吹牛，反倒要闺女在山腰铺子里偷偷替我攒药钱。",
                "Got it back? ...Heh, look at that pressed maple leaf bookmark — no stranger put that there. The shopkeeper up at the museum is my own daughter. Old fool like me spends all day thumping wood in a teahouse, while my girl runs a mountain souvenir counter secretly stashing my tonic money.");
            Side(entries, 590312, 8, BossRushItemIds.MwSouvenirMagnet, "景区盖章本", "Stamp Book",
                "盖齐观景台、石拱桥、回转窑、瞭望塔和测月站正门五枚景区纪念章，回来找老板娘兑换。",
                "Stamp the souvenir book at the overlook, stone bridge, rotary kiln, watchtower, and Lunar Survey Station gate.",
                "盖齐观景台、石拱桥、回转窑、瞭望塔和测月站正门五个章",
                "Collect all five stamps: overlook, stone bridge, rotary kiln, watchtower, and observatory gate",
                "游客早走光了，可印台里红泥还湿着呢！你若逛遍观景台、石拱桥、回转窑、瞭望塔再绕到测月站正门，把五枚纪念章盖满拿回来，我给你留枚稀罕纪念品。",
                "All the tourists left ages ago, yet the red ink pads along the trail are still wet! Stamp your book at the overlook, stone bridge, rotary kiln, watchtower, and Lunar Survey Station gate, then bring it back to me.",
                "五个红戳一个不差！给，这枚「望月坝 · 夜游」冰箱贴拿好了——其实这景区压根没卖出去几张套票，五个印台还是我跟爹夜里一道挨个儿刷油添满的，总算等来一个真的走完的人。",
                "All five red stamps, crisp and clean! Here — take this Moonwatch Dam Night Tour magnet. Honestly we barely sold a handful of passbooks before the roads closed; my dad and I oiled those five ink pads together just waiting for one traveler who'd actually walk the whole ridge.");
            Side(entries, 590313, 9, 0, "讲解词", "Tour Notes",
                "到坝史馆地下库房的文物修复间，取回那卷泛黄的手写讲解底稿。",
                "Recover the yellowed handwritten tour script draft from the restoration room beneath the Dam Museum.",
                "到地下库房的文物修复间取回手写底稿",
                "Recover the handwritten draft from the restoration room below the museum",
                "我在沙盘旁念了十几年「明月不落」，声音早就哑了。可当年头一回编这套词的最初手稿还锁在地下文物修复间里——你去帮我拿上来看看。",
                "I've recited 'the moon never sets' beside that sand table for over a decade till my voice went hoarse. The original handwritten draft is still locked in the downstairs restoration room — bring it up for me.",
                "……念着真动听啊，可惜当年「改名统一口径」那段批注下头署的「小马」，就是刚分来站里的我。那会儿图个省事把七号组一盏片场灯写成祥瑞，一圆谎就圆到胡子全白，倒把东山头那些真信了的人耽误了十九年。",
                "...Sounds poetic enough on paper, doesn't it? What a pity the 'Young Ma' who penned this script and got stamped by the director was me, fresh out of school. Spun one film crew's floodlight into folklore to finish a brochure early — and watched my lie trap half the ridge on East Hill till my beard went white.");
            Side(entries, 590314, 10, 72, "对表", "Cross-check",
                "趁夜色去测月站外天线阵，抄回三块高台仪表的夜晚读数。",
                "Head out to the Lunar Survey Station antenna array at night and record all three meter readings.",
                "夜里去天线阵，读三块仪表的数",
                "Read all three meters at the antenna array at night",
                "白天的日照热胀冷缩干扰太大，只有半夜星稀时激光回波才准。今晚夜深了去外头天线阵跑一趟，把那三块表的数原样抄回来。",
                "Daylight thermal drift ruins the baseline; only dead-of-night laser returns tell the truth. Slip out to the antenna array tonight and bring back all three meter figures as they stand.",
                "……丝毫没动，跟十九年零十一个月前头一天测的一模一样。天上的月亮每夜绕着地球走，哪有连续二十年一寸不动、只随着库区风声轻轻晃的月亮？早该停手了……却又不敢停。",
                "...Not a single minute of arc moved — identical to day one, nineteen years and eleven months ago. Real moons cross the sky every night. None hangs stationary for twenty winters, swaying only with river gusts... We should have stopped years ago, yet none of us dared.");
            Side(entries, 590315, 10, 0, "最后一页", "The Last Page",
                "下到测月站地下观测室井底，取回留在观测台上那张最后一页记录。",
                "Descend to the bottom of the underground observation shaft and bring back the final sheet from the bench.",
                "下到地下观测室井底，带回观测台上最后一页记录",
                "Bring back the last observation sheet from the bottom of the shaft",
                "井底门叫望舒站长锁着，只准值夜的人下。你要是本事进得去，去下面观测台替我把最后一页签满字的记录拿出来，别让它烂在潮气里。",
                "Chief Wangshu keeps the shaft door locked to non-shift hands. If you manage to get down to the bench, bring up that last signed sheet before the damp eats the ink.",
                "……嗯，你留着收好吧。明天一早再对最后一次表就满整二十年——要是那盏灯真熄了，大不了我去山腰小铺里听几天书、含一颗邮差捎来的薄荷糖。",
                "...Mmm, you keep it safe. One last check tomorrow morning makes an even twenty years. If that floodlight ever finally burns out, I'll just head down to the teahouse, listen to a story, and suck on one of those peppermint drops the postman brought.");
            Side(entries, 590316, 11, 340, "保险丝", "Fuses",
                "去水泥厂机修间找石伯拿一盒耐压保险丝，带回交给老电。",
                "Collect a box of heavy-duty fuses from Uncle Shi at the cement plant workshop for Sparky.",
                "去水泥厂机修间，找石伯拿一盒保险丝",
                "Collect a box of fuses from Uncle Shi at the cement plant workshop",
                "测月站天线阵这头稳压盒老跳保险，新规格的全断货了！山下面水泥厂机修间老石手头还攒着一盒老式厚铜保险丝，顺路替我去取一盒来——别提是我要的。",
                "Voltage box on this antenna array keeps blowing fuses, and standard stock ran dry months ago! Old Shi down at the cement plant workshop hoards heavy-gauge copper fuses. Grab a box for me — just don't say who asked.",
                "……嘶啦，合上啦！听这动静，稳得跟当年三号窑主电箱一模一样……那老头子给的不是旧存货，盒角那截焊锡还是热乎的，八成是现剪了自己的备用母线替我凑的。",
                "...Zzzap — closed clean! Hum steady as Kiln Three's main breaker box... That stubborn old man didn't give you dusty stock either; the solder tab on the corner's still warm. He cut his own spare busbar for me.");
        }

        private static void Side(List<NpcQuestDef> entries, int id, int resident, int gift, string zh, string en,
            string bodyZh, string bodyEn, string goalZh, string goalEn, string acceptZh, string acceptEn, string finishZh, string finishEn)
        {
            int chain = NpcQuestCatalog.FirstMoonwatchChain + resident;
            int index = 0;
            foreach (var quest in entries) if (quest.Chain == chain) index++;
            entries.Add(new NpcQuestDef
            {
                Chain = chain, Index = index, QuestId = id, GiftTypeId = gift,
                NameZh = zh, NameEn = en, BodyZh = bodyZh, BodyEn = bodyEn, GoalZh = goalZh, GoalEn = goalEn,
                AcceptZh = acceptZh, AcceptEn = acceptEn, FinishZh = finishZh, FinishEn = finishEn,
                Money = index == 0 ? 1500 : 3000, Exp = index == 0 ? 800 : 1500,
                Facts = new[] { NpcQuestFact.MoonwatchSide + (id - Start) }, FactGoals = new[] { 1 }
            });
        }
    }
}
