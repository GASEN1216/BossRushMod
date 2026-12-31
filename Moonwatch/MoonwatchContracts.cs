using System.Collections.Generic;

namespace BossRush
{
    internal static class MoonwatchContracts
    {
        internal const int Start = 590300;
        internal const int Count = 20;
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
                "结一点没动。头一回只掂了半块沾窑灰的断砖试试手稳不稳——朝奉那边的真货都是林场整张皮子，管不住手嘴的，老街当铺留不住你。",
                "...Knot held clean. Put half a kiln-ash brick in there this round to see if your hands keep still. Pawnbroker's real lots are whole hides from the pens — itchy fingers don't stay on Old Street.");
            Side(entries, 590301, 1, 47, "徒弟的饭盒", "An Apprentice's Lunch",
                "石伯想请你把一只擦得锃亮的旧铝饭盒放进测月站宿舍楼的三号柜。",
                "Uncle Shi asks you to place a polished aluminum lunch tin inside locker three at the Lunar Survey Station dorm.",
                "把铝饭盒放进测月站宿舍楼的三号柜",
                "Leave the lunch tin in locker three at the observatory dorm",
                "我当年手把手带出来的徒弟，如今在东山测月站当卫队，跟咱们水泥厂早各走各路了。你顺路把这只铝饭盒搁进测月站宿舍三号柜，别露面，也别说是我叫送的。",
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
                "你翻到这三张单子底下了？大半高标号熟料，竟全拉去给七号组浇「月宫」布景底座！烧塌三座窑、呛坏半厂老伙计的肺，临了只听见人家许了一句片尾字幕。",
                "Look at the bottom line of all three sheets: most of that high-grade clinker went to cast Film Unit Seven's Moon Palace set! Burned three kilns down and wrecked half the crew's lungs for a promised credit line we never saw.");
            Side(entries, 590303, 2, 16, "档案卡", "Index Cards",
                "小叶托你从林场兽栏门上取回三张失散的兽栏档案卡。",
                "Xiaoye asks you to recover three pen index cards from the Forest Farm pens.",
                "从兽栏门上取回三张档案卡",
                "Collect three index cards from the pen gates",
                "风把几号栏门口夹的牛皮档案卡吹乱了。要是有空过林场兽栏，顺手帮我揭三张带回来，里头记着它们的来路。",
                "Wind tore a few manila index cards loose around the pen gates. If you swing past the forest pens, pull three off the doors for me — every note on where they came from is on those slips.",
                "三张卡凑齐了！一张记着零号区草坡上的蹄子，一张沾着仓库机油，还有一张全是黑沼淤泥——发水那会儿，全山的野物竟都被望月坝挡进林子里了。",
                "All three cards match! Ground Zero grass hooves on one, warehouse grease on the next, black marsh silt on the last. Ever since the high water, the dam has funneled half the valley's wildlife straight into our woods.");
            Side(entries, 590304, 2, BestiaryItemIds.Material(3, BestiaryItemIds.MaterialCommon), "六号重栏", "Pen 6",
                "小叶不忍六号重栏里那头大兽关在铁门里，求你打开栏门放它回林子。",
                "Xiaoye cannot bear leaving the big beast locked in Pen 6 and asks you to release it safely back to the woods.",
                "打开六号重栏的门，让里面关着的兽活着回林子",
                "Open Pen 6 and let the beast inside return to the woods alive",
                "六号重栏里还关着一头大个儿，原本早该签字放归的，可「帮忙的人」锁死铁门就不露面了……行行好，帮我把六号栏打开，别伤着它。",
                "There's still a big one locked inside Pen 6. It was cleared for release ages ago, till the folks 'here to help' bolted the steel gate and vanished... Do me a favor, open Pen 6 without hurting it.",
                "跑掉啦？刚才灌木响了两下就没影了。早些年老站长还在时，哪容得套索在林场门口支肉摊子。",
                "Clean away? Heard the brush shake twice, then nothing. Back when the old keeper ran these pens, Lasso would never have dared hang meat tags on his gates.");
            Side(entries, 590305, 3, 70, "药钱", "The Medicine Bill",
                "山货郎托你把一袋零碎银钱送到老街孙婆手里，了结一桩陈年药账。",
                "Hill Peddler asks you to carry a coin pouch to Granny Sun at Old Street to settle an old medicine debt.",
                "把钱袋交到老街集市孙婆手里",
                "Deliver the purse to Granny Sun at Old Street market",
                "山里草药贵，我老娘当年拖欠了老街孙婆好几副风湿膏，一直抹不开面子亲自递钱。这袋子点数刚好，劳你替我搁她摊上。",
                "Mountain herbs cost real silver. Years back my ma owed Granny Sun at Old Street for poultices, and I've been too ashamed to face her with an unpaid bill. Counted it twice — set this pouch on her counter for me.",
                "孙婆真收下了？这老太太竟托人回话，叫我下回别揣铜板、直接上门喝碗姜茶——敢情她好多年前就把老娘那页账撕了，就我自个儿拿条旧账绳捆着自个儿。",
                "Granny Sun actually took it? Sent word back telling me not to pack coin next time, just drop by for ginger tea — turns out she tore Ma's ledger page out years ago. Only one still keeping score was me.");
            Side(entries, 590306, 4, 140, "进货", "Restocking",
                "去水泥厂磅房或守备营废墟找回两只没进水的弹药箱，交给赵二。",
                "Fetch two dry ammo crates from the cement plant weighhouse or guard camp ruins for Zhao Er.",
                "从水泥厂磅房或守备营找来两只弹药箱",
                "Fetch two ammo crates from the weighhouse or the guard camp",
                "镇上天天闹风声，老街墙角这几个货架早快空了！水泥厂磅房和守备营还有两箱没受潮的存货，你给弄回来，价钱按市面折算。",
                "Rumors keep flying and my corner shelves are bare! There are still two dry ammo crates stashed in the plant weighhouse and guard camp. Haul them back and I'll tally your cut fair.",
                "一点没潮，铜壳还贼亮！瞧这箱底钢印，全是守备队前年领的防汛配额！赵二我只管照价散卖，可不敢打听坐地虎从哪条线收出来的货。",
                "Bone dry, brass still gleaming! Look at the crate stamps — old flood-defense issue from the dam garrison! Look, I just retail by the box; never ask how Racketeer gets his stock.");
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
                "那个老绿邮筒其实停清箱十来年了，老街散下来的人早搬到下游各地。可把封口信塞进去听到叮当落底的那一刻，总算像替写信的人交过差了。",
                "Nobody's cleared that green mailbox in ten years, and folks on those envelopes scattered downriver ages ago. Still, hearing an envelope thump inside the slot feels like somebody finally got their letter handed over.");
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
                "The Racketeer in the teahouse wants my clapper going every day, and I left the second half of The Moonlit River Chronicle at the Dam Museum gift shop! Go fetch it from the shopkeeper for me.",
                "取来啦？哟，书页里还夹着片干枫叶……这丫头，嘴上天天嫌我在戏台胡诌，转头倒替我把折角全都捋平了。行了，别往山腰铺子里透风，叫她听见又要絮叨我老把药忘在茶壶后头。",
                "Got it back? Heh, a pressed maple leaf right inside... That girl swears I talk nonsense on stage, yet she still irons out every dog-eared corner. Keep mum up at the gift counter — if she catches wind, I'll get another lecture about leaving my tonic behind the kettle.");
            Side(entries, 590312, 8, BossRushItemIds.MwSouvenirMagnet, "景区盖章本", "Stamp Book",
                "盖齐观景台、石拱桥、回转窑、瞭望塔和测月站正门五枚景区纪念章，回来找老板娘兑换。",
                "Stamp the souvenir book at the overlook, stone bridge, rotary kiln, watchtower and Lunar Survey Station gate, then bring it back to the Shopkeeper.",
                "盖齐观景台、石拱桥、回转窑、瞭望塔和测月站正门五个章",
                "Collect all five stamps: overlook, stone bridge, rotary kiln, watchtower, and observatory gate",
                "游客早走光了，可印台里红泥还湿着呢！你若逛遍观景台、石拱桥、回转窑、瞭望塔再绕到测月站正门，把五枚纪念章盖满拿回来，我给你留枚稀罕纪念品。",
                "All the tourists left ages ago, yet the red ink pads along the trail are still wet! Stamp your book at the overlook, stone bridge, rotary kiln, watchtower, and Lunar Survey Station gate, then bring it back to me.",
                "五个红戳一个不差！给，这枚「望月坝 · 夜游」冰箱贴拿好。说实话，这景区没卖出几张套票，五个印台是我跟爹夜里挨个儿添满印泥的，总算等来一个真走完的人。",
                "All five red stamps, clean and crisp! Here, take this Moonwatch Dam Night Tour magnet. Truth is, we hardly sold any passes. Dad and I topped up those five ink pads at night, one by one, waiting for someone to actually walk the whole route.");
            Side(entries, 590313, 9, 0, "讲解词", "Tour Notes",
                "到坝史馆地下库房的文物修复间，取回那卷泛黄的手写讲解底稿。",
                "Recover the yellowed handwritten tour script draft from the restoration room beneath the Dam Museum.",
                "到地下库房的文物修复间取回手写底稿",
                "Recover the handwritten draft from the restoration room below the museum",
                "我在沙盘旁念了十几年「明月不落」，声音早就哑了。可当年头一回编这套词的最初手稿还锁在地下文物修复间里——你去帮我拿上来看看。",
                "I've recited 'the moon never sets' beside that sand table for over a decade till my voice went hoarse. The original handwritten draft is still locked in the downstairs restoration room — bring it up for me.",
                "念着倒是顺溜，可上头批「统一改名口径」那三个小字「小马」，偏偏就是当年刚进站的我！那会儿图偷懒把片场一盏大灯瞎编成祥瑞，一张嘴胡说八道，倒把东山头真信了的人耽误了十九年。",
                "Smooth enough to read aloud, wasn't it? Except the 'Young Ma' signed in red beside 'keep the story straight' was me, fresh off the bus. Dressed up one film-set floodlight as a blessing to save myself trouble, and kept folks on East Hill measuring a lie for nineteen years.");
            Side(entries, 590314, 10, 72, "对表", "Cross-check",
                "趁夜色去测月站外天线阵，抄回三块高台仪表的夜晚读数。",
                "Head out to the Lunar Survey Station antenna array at night and record all three meter readings.",
                "夜里去天线阵，读三块仪表的数",
                "Read all three meters at the antenna array at night",
                "白天的日照热胀冷缩干扰太大，只有半夜星稀时激光回波才准。今晚夜深了去外头天线阵跑一趟，把那三块表的数原样抄回来。",
                "Daylight thermal drift ruins the baseline; only dead-of-night laser returns tell the truth. Slip out to the antenna array tonight and bring back all three meter figures as they stand.",
                "一分没偏。跟十九年零十一个月前头一晚抄下来的数，小数点后头都一模一样。哪有天上的月亮二十年挪不了一寸、起江风还跟着轻轻晃的？早该收摊了……可谁敢先签那个停测的字。",
                "Not a hair off. Down to the last decimal, identical to night one, nineteen years and eleven months ago. Real moons cross the sky every night — none hangs frozen for twenty winters and sways in a river gust. We should have packed up years back... just nobody wanted to sign the shutdown sheet first.");
            Side(entries, 590315, 10, 0, "最后一页", "The Last Page",
                "下到测月站地下观测室井底，取回留在观测台上那张最后一页记录。",
                "Descend to the bottom of the underground observation shaft and bring back the final sheet from the bench.",
                "下到地下观测室井底，带回观测台上最后一页记录",
                "Bring back the last observation sheet from the bottom of the shaft",
                "望舒站长只准值夜的人下井。顺着测距筒旁的螺旋梯下到第四层，往西边那间屋走。最后一页记录还压在观测台上。替我带回来吧，别让它烂在潮气里。",
                "Chief Wangshu only lets the night shift down the shaft. Take the spiral stairs around the rangefinder down to the fourth level. The last sheet is still on the bench in the west room. Bring it back for me before the damp eats the ink.",
                "你自个儿收好吧。再熬一个月就满二十年结项，到那天那盏灯再怎么晃也和我没干系了——大不了我下山听两天书，含一颗邮差捎来的老薄荷糖。",
                "Keep it for yourself. One more month makes twenty years and closes the project — whatever that floodlight does after, I'm done with it. Might as well walk down to the teahouse for a story or two and suck on one of the postman's peppermints.");
            Side(entries, 590316, 11, 340, "保险丝", "Fuses",
                "去水泥厂机修间找石伯拿一盒耐压保险丝，带回交给老电。",
                "Collect a box of heavy-duty fuses from Uncle Shi at the cement plant workshop for Old Sparks.",
                "去水泥厂机修间，找石伯拿一盒保险丝",
                "Collect a box of fuses from Uncle Shi at the cement plant workshop",
                "测月站天线阵这头稳压盒老跳保险，新规格的全断货了！山下面水泥厂机修间老石手头还攒着一盒老式厚铜保险丝，顺路替我去取一盒来——别提是我要的。",
                "Voltage box on this antenna array keeps blowing fuses, and standard stock ran dry months ago! Old Shi down at the cement plant workshop hoards heavy-gauge copper fuses. Grab a box for me — just don't say who asked.",
                "啪！这下合得严实，跟当年三号窑主闸箱一个脾气！你看盒角那点焊锡还温着，老东西哪来的陈年存货，分明现剪了他自己的备用铜排。",
                "Snap — closed tight, same steady hum as Kiln Three's old switchboard! Look at the warm solder on the corner tab: that stubborn old man didn't have spare boxes lying around, he cut his own backup busbar for me.");
            Side(entries, 590317, 3, 0, "三座土地庙", "Three Small Shrines",
                "山货郎想请你从地里摘点东西，替他娘供到三座土地庙去。",
                "Hill Peddler asks you to pick something from the fields and leave it at three roadside shrines on his mother's behalf.",
                "从地里摘点东西，供到三座土地庙",
                "Pick something from the fields and offer it at three roadside shrines",
                "我娘从前赶集走夜路，见着土地庙就搁一头蒜，说土地公记性不好，隔久了不认人。如今她腿脚不行了。你替她走三座，地里长的随便摘一样，别空着手去就成。",
                "Ma used to walk to market in the dark, and she'd leave a head of garlic at every shrine she passed. Said the old fellow forgets faces if you stay away too long. Her legs won't carry her now. Do three for her — anything that grows will do, just don't turn up empty-handed.",
                "三座都供了？山脚那座香灰还是热的？……怪了，我还当就我娘一个人惦记这事。难怪孙婆摊上的蒜这阵子少得快。",
                "All three? And the ash at the foot of the hill was still warm? ...Funny, I thought Ma was the only one who bothered. No wonder the garlic keeps vanishing off Granny Sun's stall.");
            Side(entries, 590318, 0, 0, "听墙根", "Eavesdropping",
                "灰鼠要你躲在高秆庄稼或芦苇丛里，听来三段敌人的闲话。",
                "Grey Rat wants you to hide in tall crops or reeds and overhear three scraps of enemy talk.",
                "藏在高秆庄稼或芦苇丛里，听三段敌人的闲话",
                "Hide in tall crops or reeds and overhear three scraps of enemy talk",
                "坐地虎的人一见我就闭嘴。你面生，又肯往玉米地里钻——蹲进去别动，等他们打旁边过，听三段回来学给我听。先别动手，人一跑就没得听了。",
                "The Racketeer's crew goes quiet the moment they see me. They don't know your face, and you don't mind crawling into a cornfield. Get in, keep still, let them wander by, and bring me three things they say. No swinging at anyone first — once they run, there's nothing left to hear.",
                "翻倍？孙婆一天才卖几包姜糖，他也好意思伸手……行，这话该递给谁我有数。肉那事你先别往外说，去年吃过的人里头，有我一个。",
                "Double? Granny Sun sells maybe six bags of ginger candy a day and he wants a cut of that... Fine. I know whose ear it belongs in. And keep the meat business quiet. I was one of the people eating it last year.");
            Side(entries, 590319, 8, 0, "夜游灯", "Night Tour Lamps",
                "老板娘请你夜里把景区石板路上的五盏月亮灯拧亮。",
                "The Shopkeeper asks you to twist on the five moon lamps along the scenic area's flagstone path at night.",
                "夜里把景区的五盏月亮灯拧亮",
                "Twist on the five moon lamps in the scenic area at night",
                "「夜游」这两个字是我爹起的，灯也是他一盏盏装的。停业以后没人点了，线倒还通着，拧一下就亮。你夜里打那儿过，替我把那五盏拧上。",
                "Dad came up with the name Night Tour, and he put in every one of those lamps himself. Nobody's lit them since we closed, but the wiring's still good — one twist does it. If you pass that way after dark, turn those five on for me.",
                "我就在铺子门口看着，亮一盏数一盏。第五盏一亮，蛾子马上就围过来了，跟从前一样。往后天黑了，我自己去拧。",
                "I stood in the shop doorway and counted them as they came on. The moths were at the fifth one before I'd finished counting, same as always. From now on I'll go and turn them on myself.");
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
