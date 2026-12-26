using System;

namespace BossRush
{
    internal static class MoonwatchText
    {
        internal static string Line(string id)
        {
            var pair = Pair(id);
            return L10n.T(pair[0], pair[1]);
        }

        internal static string[] Pair(string id)
        {
            switch (id)
            {
                case "ST-01": return new[] { "找出老胶片的三条线索（{0}/3）",
                    "Track down three clues from the old film ({0}/3)" };
                case "ST-02": return new[] { "把《没剪的最后一卷》带回基地交给钟姨",
                    "Bring the Uncut Final Reel back to Auntie Bell at base" };
                case "ST-03": return new[] { "《大坝撤离演习》放映单",
                    "Dam Evacuation Drill Screening Sheet" };
                case "ST-04": return new[] { "第 7 场旁边的「次日补拍」被铅笔重重划掉了，底下写着：「真警报，没喊停。尾卷送中控一层档案室封存。」",
                    "\"Reshoot tomorrow\" beside Scene 7 is crossed out hard in pencil. Below it: \"Real siren. Never called cut. Tail reel sealed in Control 1F archives.\"" };
                case "ST-05": return new[] { "带脚印的水泥废模",
                    "Footprinted Concrete Test Slab" };
                case "ST-06": return new[] { "凝固的水泥面上，劳保胶鞋印跟蹄印、爪印、蹼印全朝坝顶挤在一块儿。背面钉着半块木头场记牌：「第 7 场·坝顶实到 41 人」。",
                    "Work-boot treads, hooves, claws, and webbed tracks all press toward the crest in set concrete. Nailed to the back is half a wooden slate: \"Scene 7 — 41 counted on crest.\"" };
                case "ST-07": return new[] { "档案铁柜最底层塞着一只防潮纸袋，封条写着「七号组·第 7 场尾卷（未剪）·交电梯班钟师傅核人数」。",
                    "Wedged at the bottom of the filing cabinet is a moisture-proof sleeve labeled: \"Unit 7 — Scene 7 Tail Reel (Uncut) — Hold for Lift Operator Bell's headcount.\"" };
                case "BossRushMoonwatch_CountHeads_1_Title": return new[] { "先数人（一）：没喊停的第 7 场",
                    "Count Heads First (I): Scene 7 Never Cut" };
                case "BossRushMoonwatch_CountHeads_1_Content": return new[] { "七号摄制组借望月坝拍宣传片《大坝撤离演习》时，原本打算在导流洞的「月宫」布景里收尾。放映厅留下的排片单上，第 7 场的「重拍」被铅笔划破了纸背，旁边只记了一行急字：「真警报，泄洪闸卡死！中控那边居然拉了总闸，工业电梯全停！全组正跟坝工赶去升降井往坝顶撤，摄影机没关。底片未剪，锁进河心岛中控楼一层档案室。」拌合站料场那边似乎还留着当天从坝顶撤换下来的水泥试块。",
                    "When Film Unit No. 7 borrowed Moonwatch Dam to shoot Dam Evacuation Drill, they planned to wrap inside the diversion tunnel's \"Moon Palace\" set. On the screening sheet left in the hall, \"Reshoot\" beside Scene 7 is gouged out in pencil, replaced by a hurried scrawl: \"Real alarm — spillway gate jammed! Control actually pulled the master switch and killed the freight lift! Crew and dam hands rushing for the shaft to evacuate to the crest, cameras still rolling. Uncut tail reel locked in Control 1F archives.\" Down by the batching yard, concrete slabs pulled from the crest that night are said to remain." };
                case "BossRushMoonwatch_CountHeads_2_Title": return new[] { "先数人（二）：湿水泥上的脚印",
                    "Count Heads First (II): Tracks in Wet Concrete" };
                case "BossRushMoonwatch_CountHeads_2_Content": return new[] { "拌合站料场角落堆着当年坝顶抢修换下来的水泥废模。那晚大雨刚停，还没干透的灰浆把所有冲上坝顶的脚印都留了下来：前面是几十双深浅不一的劳保胶鞋，紧挨着鞋印的，却是一串串山坡蹄印、沾机油的利爪印和带河泥的蹼印——没有撕咬，也没有追赶，全都顺着同一个方向往高处跑。试块背面钉着半块场记木牌：「坝顶清点：41 人，一个没少。」",
                    "Tucked in a corner of the aggregate yard lies a concrete slab pulled from the dam crest after that night's repairs. Rain had barely eased when everyone scrambled up, and the wet mortar kept every print: dozens of work-boot treads in front, and right beside them — slope hooves, oil-smudged claws, and muddy webbed feet. No signs of a struggle, no chase — every track running the same way toward high ground. Half a wooden clapper slate is nailed to the back: \"Crest headcount: 41. Not one missing.\"" };
                case "BossRushMoonwatch_CountHeads_3_Title": return new[] { "先数人（三）：留在机房的片尾",
                    "Count Heads First (III): Uncut Tail Reel" };
                case "BossRushMoonwatch_CountHeads_3_Content": return new[] { "中控楼一层档案室的铁柜底，还压着那盒标着「第 7 场·尾卷·未剪」的原片。封袋背面有场记补的一段话：「那天工业电梯断了电，全靠电梯班钟姨拿手摇把在井顶一趟趟往上绞人。轨道上的机器转到胶片走完才停，录音带最后没录到导演喊『再保一条』，只录到副场记扯着嗓子喊——『别重拍了，先数人！』」这卷片子还没给当年摇电梯的人看过。",
                    "At the bottom of a steel cabinet in the Central Control Building 1F archives sits a canister tagged \"Scene 7 — Tail Reel — Uncut.\" On the sleeve's back, the clapper loader wrote: \"Power died in the freight lift shaft that night. Operator Bell stood at the top and cranked crews up by hand, trip after trip. The dolly camera ran till the magazine ran out. Instead of the director calling 'One more for safety,' the tape caught the assistant loader shouting: 'Forget the retake — count heads first!'\" The woman who turned that crank still hasn't seen the reel." };
                case "BossRushMoonwatch_CountHeads_End_Title": return new[] { "先数人：四十一与脚印",
                    "Count Heads First: Forty-One and the Tracks" };
                case "BossRushMoonwatch_CountHeads_End_Content": return new[] { "钟姨把尾卷举在站牌车灯前看完了。胶片最后几格晃得很厉害：布景月亮的余光里，四十一名工人裹着雨衣蹲在坝顶清点工牌，钟姨拎着铜铃站在电梯塔门口，手里的钢摇把还在滴水；而在人群外圈的湿水泥上，顺着导流洞和河滩爬上来的百兽静静伏在暗处，等洪峰过去才各自散进山林。\n鸭科夫北边山沟的水最后都汇进望月坝。打那晚起，一到暴雨涨水或刮岚潮，林子里的活物还照老路摸上坝来。钟姨把这把钢摇把搁进你手里：往望月川跑的人，自个儿记着回数。",
                    "Auntie Bell held the tail strip up to the bus headlamp and watched it to the end. The final frames shake badly: in the glow of the prop moon, forty-one workers in slickers crouch on the crest checking their tags while Bell stands by the lift tower with her brass bell, her steel crank still dripping rain. Just beyond the circle of boots, beasts that climbed up through the diversion tunnel and shoals wait quietly in the wet concrete until the flood crest passes.\nAll waters from Duckov's northern valleys drain toward Moonwatch Dam. Whenever heavy rain swells the river or a Storm Surge rolls through, wild things still follow the old path up to the dam. Bell laid her worn steel crank in your palm: anyone heading up to Moonwatch had best keep their own tally." };
                case "ZY-00": return new[] { "钟姨",
                    "Auntie Bell" };
                case "ZY-010": return new[] { "打听路况",
                    "Ask About the Trip" };
                case "ZY-011": return new[] { "聊天",
                    "Talk" };
                case "ZY-012": return new[] { "交胶片",
                    "Hand Over Film Reel" };
                case "ZY-02": return new[] { "站牌刚立好。要坐车？过来让我记个数。",
                    "Sign's just gone up. Taking the bus? Step closer so I can mark the count." };
                case "ZY-03": return new[] { "去几个？……就你一个。记下了。",
                    "How many going? ...Just you. One. Marked down." };
                case "ZY-04": return new[] { "上游水沉，今天坝上要提闸。听见长笛，往高处走。",
                    "Heavy water upstream — they'll lift the gates today. When the long siren blows, get to high ground." };
                case "ZY-05": return new[] { "片场那只假月亮，昨晚又亮了。老放映机也在响。",
                    "That fake moon at the film set lit up again last night. Old projector's clattering too." };
                case "ZY-06": return new[] { "天黑起风的时候，顺水下来的不止平时那几样。留神脚下。",
                    "After dark or when a storm kicks up, stranger things ride the water down. Watch your step." };
                case "ZY-07": return new[] { "回来一个。对上了。",
                    "One back. Count matches." };
                case "ZY-08": return new[] { "上一趟没见你下车，害我多看两眼站牌。人全乎就好。",
                    "Didn't see you step off the last bus — made me check the sign twice. Good you're in one piece." };
                case "ZY-09": return new[] { "以前在厂房开货梯。上去几个，下来几个，本子上都得对平。",
                    "Used to run the powerhouse freight lift. How many went up, how many came down — the ledger had to balance." };
                case "ZY-10": return new[] { "坝顶到蜗壳层，楼梯一百一十二级。停电那晚，没人有空慢慢走。",
                    "Crest down to the scroll-case floor is a hundred and twelve steps. Night the power died, nobody had time to walk them." };
                case "ZY-11": return new[] { "七号组那帮拍戏的，收工最晚。那天警铃一响，倒是一个没落下。",
                    "Those Film Unit No. 7 folks always wrapped late. Still, when the real bell rang, not one got left behind." };
                case "ZY-12": return new[] { "……对着灯看清了。那天停了电，我一共摇了十四趟。四十一号牌子，一个没少。\n这把摇把归你了。那晚井里没电，是它把人一趟趟摇上来的。",
                    "...Held it to the lamp. Saw every frame. Power went out that night, and I cranked that cab fourteen trips. Tag one through forty-one — nobody missing.\nTake my old crank. The night the shaft went dark, this is what brought them up, one trip at a time." };
                case "ZY-13": return new[] { "四十一块牌子都在。今天去，也早点回来销个数。",
                    "All forty-one tags accounted for. If you're heading up today, come back early so I can cross you off." };
                case "ZY-14": return new[] { "那把摇把别嫌沉。真赶上厂房外头堵了路，井道里清静。",
                    "Don't complain about that crank's weight. If the doors ever get hemmed in down at the plant, the lift shaft's quiet." };
                case "AR-01": return new[] { "你刚从望月川回来？正好正好，有人给我寄了一截泡过库水的旧胶片！你看这几格——布景月亮底下，坝顶还没干的水泥上全是脚印，草坡的、钻货架的、踩海泥的混在一块儿，全朝一个方向走。再去坝上时帮我留意留意片场、料场和档案室，肯定还有没剪掉的记录！",
                    "Back from Moonwatch Vale? Perfect timing — someone sent me a strip of waterlogged film! Look at these frames: under a stage moon, wet concrete on the crest covered in tracks — grass-slope hooves, warehouse claws, tidal webs, all heading the same way. Next time you're up there, check the film set, the aggregate yard, and the archives for what didn't make the cut!" };
                case "AR-Finale": return new[] { "最后那段底片我对着台灯看完了。好家伙，原来山里的野兽那晚根本是顺着工人的胶鞋印逃山洪上的坝顶！前脚踩鞋印，后脚踩泥蹄，一坝顶的人跟兽蹲在一盏假月亮底下躲水——怪不得往后回回下大雨，它们还认这条老道儿往坝上摸。",
                    "I finished that last strip over my desk lamp. Good grief — the beasts that night followed the workers' boot prints straight onto the crest to outrun the flash flood! Muddy hooves right behind rubber soles, folks and wild beasts crouched side by side under a prop lamp waiting for high water to pass. No wonder they still take that same trail up whenever it pours." };
                case "AR-02": return new[] { "对了，百兽厅上头挂着那只纸月亮你有印象吧？早年我在望月坝下游芦苇滩里捞出来的，竹篾缝里全是河泥，我还当是什么大水鸟盘的窝，听完七号摄制组的事儿才对上号——敢情是从他们片场冲下来的备用月亮！",
                    "Oh, remember that paper moon hanging in the Beast Hall? I fished it out of the reed shoals downstream of Moonwatch Dam years ago — bamboo ribs packed with river mud. Thought it was some giant waterfowl's nest till Film Unit No. 7's story clicked: it was a spare prop moon washed off their set!" };
                case "AR-03": return new[] { "这颗星球北边山沟里的水，拐几个弯最后都往望月坝里流。水往哪儿聚，脚印就往哪儿凑——我上次蹲在浅滩卵石上数趾头印，差点叫巡坝的当成偷鱼贼。",
                    "Water from every northern valley on this planet bends around and drains into Moonwatch Dam sooner or later. Where water gathers, tracks follow — last time I crouched on the shoal pebbles counting toe prints, a dam patroller nearly mistook me for a fish poacher." };
                case "AR-04": return new[] { "岚潮刮过之后，连望月坝顶的水泥伸缩缝里都挂着带蓝星子的绒毛。有些平时只肯窝在深处实验室和风暴眼里的大家伙，夜里也顺着水汽摸上坝了。",
                    "Ever since the Storm Surge rolled through, even the expansion joints along the Moonwatch Dam crest catch tufts of fur sparking with faint blue static. Beasts that usually lurk in deep labs or the eye of the storm are creeping up the dam through the night mist now." };
                case "AR-05": return new[] { "西岸草坡上全是刨土的小爪印，跟零号区路边蹿出来的家伙一个路数。",
                    "Fresh digging-claw marks all over the west bank grass slopes — same scrappy habits as the critters darting around Ground Zero." };
                case "AR-06": return new[] { "拌合站水泥袋叫谁撕开了，爪印里还沾着机油，八成是从仓库区钻货堆过来的。",
                    "Somebody ripped open cement sacks at the batching plant and left grease-stained claw prints — smells like the crowd that prowls the Hidden Warehouse stacks." };
                case "AR-07": return new[] { "开关站外头的碎石地上有带铁锈的脚印，看着像从末班编组站顺铁道摸来的。",
                    "Rust-dusted tracks across the gravel outside the switchyard — looks like visitors padding over along the rails from Last Shift Yard." };
                case "AR-08": return new[] { "东岸食堂后头踩烂了一片野草，蹄印子挺沉，像是农场镇田埂上那帮老熟人。",
                    "Flattened weeds behind the east bank canteen and heavy hoofprints in the dirt — dead ringers for our old acquaintances from Farm Town's ridges." };
                case "AR-09": return new[] { "河滩上一早一串湿蹼印，带着股咸腥泥味儿，准是从潮闸镇顺水下来的。",
                    "A fresh line of wet webbed tracks on the shoals this morning, reeking of brackish mud — definitely drifted up from Tidegate." };
                case "AR-10": return new[] { "要是天黑透了或者起大风，坝顶和电缆沟那边还会有更凶的家伙顺着风声上来。",
                    "If you stay out past nightfall or catch a howling storm, meaner things will prowl up onto the crest and cable trenches too." };
                case "AR-11": return new[] { "哈哈，东山测月站井底那最后一页你也翻着啦？满山头戴眼镜的算了十九年零十一个月，反倒是山里的野兽打头一晚就看明白了——那哪是什么月亮，就是高处一盏暖烘烘的大灯。找活路这事儿，野兽可比学究实在多了。",
                    "Hah, you dug up that last sheet down East Hill's shaft too, eh? A whole ridge of scholars spent nineteen years and eleven months running numbers on it, while the mountain beasts figured it out night one — not a moon at all, just a warm big lamp high off the ground. Animals are much more honest about staying alive." };
                case "NW-01": return new[] { "车库里新立了去望月川的站牌，那位拿铜铃的钟姨一直在数过路的人。",
                    "A new bus stop sign for Moonwatch Vale went up in the garage — Auntie Bell's standing there with a brass bell, counting everyone who walks past." };
                case "NW-02": return new[] { "前天给坝下职工村送电池，路过断桥那会儿正好赶上上面试警笛，浅滩芦苇里的鸟扑腾起来一大片。",
                    "Delivered batteries to the staff village below the dam two days ago. Siren test went off right as I passed the broken bridge — startled a whole cloud of birds out of the shoal reeds." };
                case "NW-03": return new[] { "东山隧道口那班守备查得紧，我隔着河看见主厂房里头的行车还在动，八成那位爱拉闸的卫队长在里头坐镇。",
                    "Guards at East Hill Tunnel were checking hard. Across the river I saw the overhead crane moving inside the powerhouse — their breaker-happy captain must've been in." };
                case "NW-04": return new[] { "叮当听见车库里多了只铜铃！敲起来清清亮亮的，比铁砧边那把旧扳手还脆，下次路过叮当顺手帮它擦亮一点！",
                    "Dingdang heard a new brass bell over in the garage! Rings bright and clear — crisper than the old wrench by the anvil. Next time Dingdang passes by, Dingdang will polish it up a bit!" };
                case "NW-05": return new[] { "听说坝顶大钩子能从水里捞上老铁箱？泡过库水的零件擦干了一样响当当！",
                    "Heard the big crane hook on the dam crest can haul up sunken iron crates? Reservoir-soaked parts still clink nice and crisp once you wipe 'em dry!" };
                case "NW-06": return new[] { "从望月川回来的家伙，裤脚总沾着铁锈和青苔。要是蹚过导流洞里的冷水，先过来换干绷带。",
                    "Folks coming back from Moonwatch Vale always have rust and moss on their cuffs. If you waded through cold water in that diversion tunnel, come swap for dry bandages first." };
                case "NW-07": return new[] { "片场那边的玻璃灯壳脆得很，扎进掌心不好挑。捡碎片的时候戴副手套。",
                    "Those old lamp shells out at the film set shatter into nasty splinters. Wear gloves if you're digging through moon shards." };
                case "NW-08": return new[] { "上游望月坝一提闸，老头子这边的潮尺都得跟着跳两跳。听见长笛别贪河滩那点破烂，水可比腿快。",
                    "Whenever Moonwatch Dam lifts its gates upstream, even my tide gauges down here jump a notch. Hear that long whistle, forget the junk on the shoals — water outruns legs." };
                case "NW-09": return new[] { "那位叫「闸刀」的后生，以前管厂房总闸的时候脾气就臭，一言不合先拉电闸关门。进他地盘记得留条退路。",
                    "That \"Breaker\" fella had a foul temper back when he ran the plant's master switchboard — loved pulling the main lever and locking the doors. Leave yourself a way out on his floor." };
                case "NW-10": return new[] { "（他在铜牌上慢慢划了一行字：水往坝下聚，钟响先点人。）",
                    "(He slowly scratches a line onto his brass plate: Waters gather below the dam; when the bell tolls, count heads first.)" };
                case "NW-11": return new[] { "听船上人说北边山谷里修了座大坝，水多得像一整片海——要是引一点过来浇菜就好了。",
                    "Sailors say there's a huge dam in the northern valley holding back a whole sea—wish we could spare a trough for the garden." };
                case "NW-12": return new[] { "车库那头新挂的铜铃跟我这儿调子不一样，听着闷些，倒挺远都能听见。",
                    "That new brass bell by the garage rings lower than mine—heavier note, carries clear across the clouds." };
                case "NW-13": return new[] { "上游坝闸一开，云下水汽就重，码头木头比平日多吃两分潮。",
                    "When that upstream dam spills, damp climbs right up into the clouds and swells the pier planks." };
                case "NW-14": return new[] { "望月川的水凉得扎骨，蹚回来了别硬扛，湿靴子早点脱。",
                    "Water from Moonwatch bites straight to the bone. Pull those soaked boots off the moment you're back." };
                case "NW-15": return new[] { "山坳那边夜里有警笛回声，听着像老渡口停航前的号子。",
                    "Echo of a siren drifts up from that valley at night—sounds like the old ferry whistle before the shutdown." };
                case "BS-01": return new[] { "卫队长 · 闸刀",
                    "Captain Breaker" };
                case "BS-02": return new[] { "行车吊运",
                    "Overhead Drop" };
                case "BS-03": return new[] { "泄压",
                    "Blowdown Jet" };
                case "BS-04": return new[] { "拉闸断电",
                    "Blackout Trip" };
                case "BS-05": return new[] { "谁准你进机房的？把南门给我堵死！",
                    "Who cleared you onto the generator floor? Block the south doors!" };
                case "BS-06": return new[] { "行车走——底下让开！",
                    "Crane moving — clear the bay!" };
                case "BS-07": return new[] { "吊稳了，落！",
                    "Load steady — drop it!" };
                case "BS-08": return new[] { "管子憋满了，给你放放气！",
                    "Pipes are running full — let's bleed some pressure!" };
                case "BS-09": return new[] { "冲干净！",
                    "Flush 'em out!" };
                case "BS-10": return new[] { "都别用电了！拉总闸——应急灯亮起来！",
                    "Nobody gets power! Pull the master switch — emergency lights on!" };
                case "BS-11": return new[] { "总闸……还没锁死……",
                    "Master switch... still isn't locked..." };
                case "BS-12": return new[] { "【厂区扩音喇叭】主厂房失联！东西桥头、厂坪各班就位封锁——别让人跑出河心岛！",
                    "[Plant Tannoy] Lost contact with the Main Powerhouse! West bridge, east bridge, yard squads — seal the island! Nobody gets out!" };
                case "BS-13": return new[] { "【厂区扩音喇叭】里头没动静了——一队破南门进去搜！",
                    "[Plant Tannoy] Too quiet in there — breach team, through the south doors!" };
                case "DL-01": return new[] { "坐吊篮下坝",
                    "Down in the Gondola" };
                case "DL-02": return new[] { "空身钻廊道",
                    "Packless Through the Gallery" };
                case "DL-03": return new[] { "摇铃过渡",
                    "Ferry Across the Shoals" };
                case "DL-04": return new[] { "升井出厂",
                    "Up the Powerhouse Shaft" };
                case "DL-05": return new[] { "拉闸之人",
                    "Breaker Tripped" };
                case "DL-06": return new[] { "顶着洪峰走",
                    "Out Before the Crest Clears" };
                case "DL-07": return new[] { "片场兑片",
                    "Negative Claimed" };
                case "DL-08": return new[] { "远客留步",
                    "River Visitor Felled" };
                case "DL-09": return new[] { "亲手提闸",
                    "Hand on the Spillway" };
                case "DL-10": return new[] { "水帘钻出",
                    "Behind the Water Curtain" };
                case "DL-11": return new[] { "冲出合围",
                    "Broke the Island Cordon" };
                case "DL-12": return new[] { "替岗答到",
                    "Answered for the Post" };
                case "ZY-15": return new[] { "领铃",
                    "Take the Bell" };
                case "ZY-16": return new[] { "记了六回了。给你个铃，数不过来的时候，听它数。",
                    "Six entries. Take the bell. When you lose count, let it count." };
                case "ZY-17": return new[] { "十二样都记上了。我当年也没你记得全。",
                    "All twelve. I never kept a book this full myself." };
                case "ZY-18": return new[] { "……他那天也是照规矩办事。拉闸的人，也在那四十一个里头。",
                    "...He did it by the book that day. The man who pulled the switch was one of the forty-one, too." };
                case "ZY-19": return new[] { "东山头那帮人，真对着片场那盏灯算了十九年？当年七号组吊灯架的时候，我就在坝顶看着。早跟过路的人提过一嘴，没人爱听。",
                    "That lot on East Hill really spent nineteen years measuring a film-set lamp? Watched Unit Seven hoist that rig from the dam crest myself. Mentioned it once to folks passing through — nobody cared to hear it." };
                case "ST-08": return new[] { "泡过水的值班日志",
                    "Water-Stained Shift Log" };
                case "ST-09": return new[] { "抽屉底下压着一本泡过水又晾干的值班日志，纸页起了皱。第 7 场那天那页只写了三行，字一行比一行重：「19:40 上游来水超警。」「19:52 为保机组，总闸已拉。——值班长」「电梯停在半井。钟师傅在摇。」",
                    "Under the drawer lies a shift log that was soaked and dried, its pages warped. The page for the day of Scene 7 has only three lines, each pressed harder than the last: \"19:40 Upstream inflow over alarm level.\" \"19:52 Master switch pulled to protect the units. — Shift Chief\" \"Lift stuck halfway down the shaft. Master Bell is cranking.\"" };
                case "BS-14": return new[] { "翻过我抽屉里的本子了？废话少说——当年保机组我敢拉闸，今天守这座坝，我照样拉！",
                    "Been rooting through my desk drawer? Save your breath — I pulled that switch to save the units back then, and I'll pull it again to hold this dam today!" };
                case "BS-15": return new[] { "……跟钟姐说一声……四十一号，下班了。",
                    "...Tell Sister Bell... tag forty-one is clocking off." };
                case "BossRushMoonwatch_BreakerLog_Title": return new[] { "拉闸的人",
                    "The One Who Pulled the Switch" };
                case "BossRushMoonwatch_BreakerLog_Content": return new[] { "中控楼一层北头的办公室，如今归卫队长「闸刀」用。抽屉底压着那本泡皱了的值班日志，第 7 场那页签字的值班长正是他。按水电站规程，下游泄洪闸卡死、水位超警时若不立刻拉断主闸，三台带电运转的机组进水短路，整座厂房和坝基都保不住。\n那天晚上，全厂的人都看见中控拉死了总闸、电梯停在半井；日志最后一栏只留了一笔：「电梯停在半井。钟师傅在摇。」后面再没有翻页，可他自己往后的班表，一页也没离过这座坝。",
                    "The north office on Central Control Building 1F belongs to Captain Breaker now. Pressed at the bottom of the drawer is that warped shift log — and the Shift Chief who signed the Scene 7 page is him. By station code, when the spillway jams under flood level, failing to trip the main breaker lets water hit three live turbines and takes the powerhouse with them.\nEveryone on the floor that night saw Control kill the power and strand the freight lift mid-shaft. The log ends with a single line: \"Lift stuck halfway down the shaft. Master Bell is cranking.\" No page follows — yet every duty roster since shows he never once left this dam." };
                case "BB-01": return new[] { "【施工支洞考勤板】四十一只挂钩上的铝牌整整齐齐，全都翻在绿漆「已到」那一面。角落留着一行粉笔小字：「第 7 场夜班，41 人全上坝顶，无一漏记。——钟」",
                    "[Adit Attendance Board] All forty-one aluminum tags hang neatly flipped to the green \"Present\" side. Chalk note in the corner: \"Scene 7 night shift — all 41 up on the crest. Not one missed. — Bell\"" };
                case "BB-02": return new[] { "【交接班黑板】今日大修：1 号机（南首台）。转子已吊至安装间，1 号机严禁合闸；水车室与 1 号尾水管已抽干开盖，2、3 号机待并网。",
                    "[Shift Handover Board] Overhaul today: Unit 1 (south bay). Rotor lifted to erection bay — DO NOT ENERGIZE UNIT 1. Units 2 & 3 ready for line power." };
                case "BB-03": return new[] { "【交接班黑板】今日大修：2 号机（中台）。转子已吊至安装间，2 号机严禁合闸；水车室与 2 号尾水管已抽干开盖，1、3 号机待并网。",
                    "[Shift Handover Board] Overhaul today: Unit 2 (middle bay). Rotor lifted to erection bay — DO NOT ENERGIZE UNIT 2. Units 1 & 3 ready for line power." };
                case "BB-04": return new[] { "【交接班黑板】今日大修：3 号机（北末台）。转子已吊至安装间，3 号机严禁合闸；水车室与 3 号尾水管已抽干开盖，1、2 号机待并网。",
                    "[Shift Handover Board] Overhaul today: Unit 3 (north bay). Rotor lifted to erection bay — DO NOT ENERGIZE UNIT 3. Units 1 & 2 ready for line power." };
                default: throw new ArgumentException(id);
            }
        }

        internal static readonly string[] Pages =
        {
            "BossRushMoonwatch_CountHeads_1",
            "BossRushMoonwatch_CountHeads_2",
            "BossRushMoonwatch_CountHeads_3",
            "BossRushMoonwatch_CountHeads_End",
            "BossRushMoonwatch_BreakerLog",
        };

        internal const string DutyLogKey = "BossRushMoonwatch_DutyLog";

        internal static void Inject()
        {
            LocalizationHelper.InjectLocalization(MoonwatchZhongYi.NameKey, Line("ZY-00"));
            foreach (var page in Pages)
                foreach (var suffix in new[] { "_Title", "_Content" })
                    LocalizationHelper.InjectLocalization("Note_" + page + suffix, Line(page + suffix));
            InjectDutyLog(0);
        }

        internal static void InjectDutyLog(int dutyMask)
        {
            int count = 0;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < 12; i++)
            {
                bool got = (dutyMask & (1 << i)) != 0;
                if (got) count++;
                string label = Line("DL-" + (i + 1).ToString("00"));
                sb.Append(got ? L10n.T("[已记] ", "[Done] ") : L10n.T("[  ] ", "[  ] "));
                sb.AppendLine(label);
            }
            sb.AppendLine();
            sb.Append(L10n.T(
                string.Format("累计完成 {0}/12 项（满 6 项可向钟姨领「到站铃」，满 12 项达成全勤）。", count),
                string.Format("Logged {0}/12 entries (6 unlocks Auntie Bell's Arrival Bell; 12 completes Attendance).", count)));
            LocalizationHelper.InjectLocalization("Note_" + DutyLogKey + "_Title",
                L10n.T("望月坝值班簿（" + count + "/12）", "Moonwatch Dam Duty Log (" + count + "/12)"));
            LocalizationHelper.InjectLocalization("Note_" + DutyLogKey + "_Content", sb.ToString());
        }
    }
}
