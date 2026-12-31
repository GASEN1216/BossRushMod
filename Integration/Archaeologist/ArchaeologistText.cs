// ============================================================================
// ArchaeologistText.cs - 考古学家说的话（全部中英双语，取用时按当前语言解析）
// ============================================================================
// 性格：痴迷的话痨。说起野兽停不下来，常忘了自己站在哪，偶尔冒一句冷笑话。只讲见闻，不报数字、不讲机制。
// ============================================================================

using System;

namespace BossRush
{
    internal static class ArchaeologistText
    {
        internal const string NameKey = "BossRush_Actor_bestiary_archaeologist_Name";
        internal static string Name { get { return L10n.T("考古学家", "Archaeologist"); } }
        internal static string TalkVerb { get { return L10n.T("聊天", "Chat"); } }
        internal static string QuestVerb { get { return L10n.T("任务", "Quests"); } }

        private static string[] L(string cn, string en) { return new[] { cn, en }; }

        // ---------------- 头一回见面 ----------------

        internal static string[][] Intro(bool ownsCodex)
        {
            return new[]
            {
                L("别动！你踩着一枚脚印了！", "Don't move! You're standing on a footprint!"),
                L("……哦，是你自己的。那没事，踩吧。", "...Oh. It's yours. Never mind, carry on."),
                L("我是考古学家。本来是来挖骨头的，挖着挖着，骨头自己站起来走了。", "I'm an archaeologist. I came to dig up bones. Then the bones got up and left."),
                L("这颗星球最近不对劲。草坡上、货架底下、海泥里头，冒出来好些从没见过的家伙。", "Something's off with this planet lately. Grass slopes, warehouse shelves, tidal mud: creatures nobody's ever seen, everywhere."),
                L("白天一拨，天黑换一拨，下场雨又换一拨。我三天没睡，就为了看它们交班。", "One bunch by day, another after dark, and a third when it rains. I stayed up three nights to watch the shift change."),
                ownsCodex
                    ? L("你也有图鉴？正好，我把认得的几种抄在里头了。后头全是空白页。", "You've got a codex too? Good. I've copied in the few I know. The rest is blank pages.")
                    : L("这本图鉴你拿着。我认得的几种记在里头了，后头全是空白页。", "Here, take this codex. The few I know are written down. The rest is blank pages."),
                L("你打倒一种，纸上就多一种。别问我为什么，我问过它，它不说。", "Bring one down and it shows up on the page. Don't ask me why. I asked the book. It won't say."),
                L("我就在基地里转悠。有新鲜事来找我。没有也来，我这儿一直有。", "I'll be wandering around the base. Come find me when you've got news. Come anyway. I've always got some.")
            };
        }

        // ---------------- 平时聊天 ----------------

        private static readonly string[][][] Chats =
        {
            new[] { L("草坡上那几只你看见没？白天懒洋洋的，天一黑，原地就换了一批。", "Seen the ones on the grass slope? Lazy all day. After dark it's a whole different crowd."),
                    L("我蹲了一晚上想看它们交班。班没看着，蚊子倒是换了三拨。", "I sat up all night to catch the shift change. Missed it. The mosquitoes changed shift three times.") },
            new[] { L("下雨天别急着往回跑。有的家伙就爱淋雨，雨一停，溜得比谁都快。", "Don't rush home when it rains. Some of them love it. The moment it stops, they're gone.") },
            new[] { L("我问过一只提灯的，灯油是哪儿来的。它追了我三条街。", "I asked a lantern one where it gets its oil. It chased me three blocks."),
                    L("……应该是不想说。", "...I think that's a no.") },
            new[] { L("我们说到哪儿了？哦，骨头。", "Where were we? Right, bones."),
                    L("不对，那是昨天。昨天说到哪儿了？", "No, that was yesterday. Where were we yesterday?") },
            new[] { L("仓库里有的箱子会喘气。你敲一下，它要是往后缩，那就不是箱子。", "Some crates in the warehouse breathe. Knock on one. If it flinches, it isn't a crate.") },
            new[] { L("窝里那些大家伙都恋家。你退远了它不追，你再回来，它还记得你。", "The big ones in the nests are homebodies. Back off and they won't follow. Come back and they remember you.") },
            new[] { L("我把手伸进过一个窝。别学我。", "I stuck my hand in a nest once. Don't."),
                    L("手还在。手套没了。", "Still have the hand. Not the glove.") },
            new[] { L("天上要是红了，先别顾着看月亮。看脚底下。", "If the sky turns red, don't stare at the moon. Watch your feet.") },
            new[] { L("有两种家伙见面就打。你不用劝，蹲着看就行，打完地上总能剩点什么。", "There are two kinds that fight on sight. No need to break it up. Sit and watch. Something always gets left behind.") },
            new[] { L("尸体搁久了会少东西。", "Leave a body long enough and things go missing from it."),
                    L("不是我拿的。我就数过一回。", "It wasn't me. I only counted them. Once.") },
            new[] { L("你要是听见有谁在外头喊，别应。它喊的是它那一窝，不是你。", "If you hear something calling out there, don't answer. It's calling its pack, not you.") },
            new[] { L("金羽毛那只，我追了两年。它跑一步顶我三步，还回头看我。", "I've chased that golden-feathered one for two years. One of its steps is three of mine, and it looks back to check on me.") },
            new[] { L("钓鱼的时候线往下一沉，先别高兴。", "When the line goes heavy, don't celebrate yet."),
                    L("上回我师兄一提竿，提上来的那位比他高。", "Last time my senior reeled one in, it was taller than him.") },
            new[] { L("外头有时候能捡着蛋。捡着了别吃，找个窝捂着，它认头一个看见的。", "Sometimes you'll find an egg out there. Don't eat it. Keep it warm in a nest. It takes to the first face it sees."),
                    L("越好看的越难捡。好看的都知道自己好看。", "The prettier they are, the rarer the egg. The pretty ones know they're pretty.") },
            new[] { L("一只鸭子走进考古坑，问我挖着什么了。", "A duck walks into my dig and asks what I've found."),
                    L("我说，挖着你爷爷了。它说，你怎么骂人。", "I said, your grandfather. It said, no need to be rude.") },
            new[] { L("你知道骨头为什么不怕冷吗？", "You know why bones never feel the cold?"),
                    L("它连肉都脱了。", "They've already taken everything off.") },
            new[] { L("我本子上有一页是你。别紧张，就三个字：还活着。", "One page in my notebook is you. Relax. It just says: still alive.") },
            new[] { L("同一种打多了，它们那一族见着你就腿软。这事儿在它们那边传得比电报还快。", "Beat enough of one kind and the whole family goes weak at the knees around you. Word travels faster than telegraph with that lot.") },
            new[] { L("风暴里的羽毛会噼啪响。我夹在耳朵后头睡了一觉，醒来全基地的灯都亮着。", "Feathers from the storm crackle. I slept with one behind my ear. Woke up and every light in the base was on.") },
            new[] { L("雪地里那位白的，趴下就找不着了。我也找不着，所以我不去。", "The white one in the snow disappears the moment it lies down. I can't find it either. So I don't go.") },
            new[] { L("走路的时候留神脚下。会钻地的那种，过来之前地上先鼓一道。", "Watch the ground when you walk. The burrowing kind raises a little ridge before it gets to you.") },
            new[] { L("我不是胆小，我这叫保护样本。样本是我自己。", "I'm not a coward. It's called preserving the specimen. The specimen is me.") },
            new[] { L("岛上那些长翅膀的，落地先看你手里有没有吃的。", "The winged ones up on the islands check your hands for food first."),
                    L("……也可能是在看手。", "...Or they're looking at the hands.") },
            new[] { L("有人问我，考古的怎么研究起活的来了。等它死了再研究，多没礼貌。", "People ask why an archaeologist studies the living. Waiting until they're dead seems rude.") },
            new[] { L("我昨天又迷路了。在基地里。", "I got lost again yesterday. In the base.") },
            new[] { L("这只碗有年头了，你看这个豁口……", "This bowl is ancient. Look at that chip..."),
                    L("哦，是你的碗。我还以为出土了。", "Oh. It's your bowl. I thought I'd dug it up.") }
        };

        internal static int ChatCount { get { return Chats.Length; } }
        internal static string[][] Chat(int index) { return Chats[index]; }
        internal static int MutterCount { get { return Mutters.Length; } }

        private static readonly string[][] Mutters =
        {
            L("这块砖有年头了。", "This brick has seen things."),
            L("别踩，有脚印！", "Careful, footprints!"),
            L("三根脚趾……不对，四根。", "Three toes... no, four."),
            L("我刚才是往左走的吧？", "I was going left, wasn't I?"),
            L("谁把化石收进冰箱了？", "Who put the fossil in the fridge?"),
            L("嘘，它在换毛。", "Shh. It's molting."),
            L("记一笔，记一笔。", "Write that down, write that down."),
            L("这味儿，昨晚来过。", "That smell. It was here last night."),
            L("笔呢？……哦，在耳朵上。", "Where's my pen? ...Oh. Behind my ear."),
            L("今天的云像一只大的。", "Today's cloud looks like a big one."),
            L("它要是会写字，得给我写封投诉信。", "If it could write, I'd be getting complaints."),
            L("我走到哪儿了？", "Where did I end up?")
        };

        internal static string Mutter(int index)
        {
            string[] line = Mutters[index % Mutters.Length];
            return L10n.T(line[0], line[1]);
        }

        // ---------------- 见着什么、说起什么（每件只说一回） ----------------

        private static readonly string[][][] Topics =
        {
            // 0 第一次碰上少见的
            new[] { L("等等。你身上那股味儿……你碰上那只好看的了？", "Wait. That smell on you... you ran into one of the pretty ones, didn't you?"),
                    L("我追了两年，就捡着过一根毛。你倒好，出门就撞上。", "Two years of chasing and all I ever got was one feather. You just walk out the door and bump into it."),
                    L("别说了，别说了。……它什么颜色？", "Don't tell me, don't tell me. ...What colour was it?") },
            // 1 找着一处巢穴
            new[] { L("你找着一个窝？在哪儿？不不不，别说，我会去的。", "You found a nest? Where? No, don't say. I'd go."),
                    L("窝边上的草都是往外倒的，它出门就是那么出的，不绕路。", "The grass around a nest always lies outward. That's how it leaves home. It doesn't go around things."),
                    L("它要是没在家，别在门口等。它回来的时候也不绕路。", "If it's out, don't wait at the door. It doesn't go around things on the way back either.") },
            // 2 拆穿过会喘气的箱子
            new[] { L("你也碰上会喘气的箱子了？我就说嘛！他们都说我该多睡觉。", "You met a breathing crate too? I knew it! They all told me to get more sleep."),
                    L("它在那儿蹲了不知道多少年，就等一只手伸过来。耐心比我好。", "It sits there for who knows how many years, waiting for one hand. More patience than I've got."),
                    L("我现在开抽屉之前都先敲门。", "These days I knock before opening a drawer.") },
            // 3 见过红月亮底下的那一团
            new[] { L("天红的那晚你在外头？", "You were outside on the red night?"),
                    L("它们平时见了面就咬，那晚却站成一排，谁也不理谁，都往一个方向看。", "Normally they bite each other on sight. That night they stood in a row, ignoring each other, all looking the same way."),
                    L("我也顺着看了。……以后你别看。", "I looked too. ...Don't.") },
            // 4 领到第一面旗
            new[] { L("哟，旗子！它们那边管这个叫「那个谁」。", "Oh, a banner! Over on their side that's called 'You-Know-Who'."),
                    L("只要攒出这名声，那一族见着你气势就矮半截。手里这面旗爱留着还是送人，都随你——账已经记在它们心里了。", "Once you've earned that name, that whole family ducks its head around you. Keep the banner or gift it away - they already know who you are.") },
            // 5 记下第一张巢穴里的图纸
            new[] { L("这图纸是窝里翻出来的？你看这笔道，不是拿笔画的，倒像爪子挠出来的。", "This blueprint came out of a nest? Look at these lines. No pen drew this."),
                    L("照着做一身，它们会以为你是亲戚。远房的。", "Make a set from it and they'll take you for family. Distant family.") },
            // 6 岚潮翻过来以后
            new[] { L("你听见了没？风换调了。", "Hear that? The wind changed key."),
                    L("风暴区那位倒下的时候，天上裂了一道。从那以后，灰云漫过每一张图，野外还立起了会转的风眼，兽群一卷进去就泛岚光。", "When that one fell in the storm zone, the sky cracked. Ever since, grey clouds spill across every map and turning wind-eyes draw beasts into the gale."),
                    L("我本来想写「原因不明」。写到一半，风眼把我的墨水瓶也吸歪了。", "I was going to write 'cause unknown'. Halfway through, a gust tilted my inkwell.") },
            // 7 逮着过小家伙
            new[] { L("你鞋上有毛，小的。你遇上那些溜边儿跑的了。", "There's fluff on your boot, the small kind. You met the ones that run along the edges."),
                    L("别看它们小，我的地图就是它们啃的。啃完路线倒是对了。", "Small, sure. They chewed up my map. After that the route was actually right.") },
            // 8 九处地方各认得一种
            new[] { L("你跑遍了？九个地方都认得一两只？", "You've been everywhere? You know one or two from all nine places?"),
                    L("我画过一张图，把它们连起来，想看看都从哪儿来的。", "I drew a chart once, joining them all up, to see where they come from."),
                    L("连出来是只鸭子。我可能是饿了。", "It came out as a duck. I may have been hungry.") },
            // 9 认全了
            new[] { L("……满了？本子满了？", "...Full? The book is full?"),
                    L("我以为这辈子填不完的。你等会儿，我眼睛里进灰了。", "I thought I'd never fill it in this lifetime. Give me a minute, there's dust in my eye."),
                    L("行。往后我不用再怕它们了。我可以改去怕别的了。", "Right. I don't have to be afraid of them any more. I can go and be afraid of something else.") },
            // 10 攒到三面旗（2026-12-09）
            new[] { L("三面了？你屋里快挂不下了吧。", "Three now? You must be running out of wall."),
                    L("我听说它们那边也有个本子，专记你。你那页比我这一整本还厚。", "I hear they keep a book over there too, just about you. Your page is thicker than my whole notebook.") },
            // 11 本子认过一半（2026-12-09）
            new[] { L("本子过半了。我数了三遍，怕自己数错。", "Past halfway. I counted three times in case I got it wrong."),
                    L("后半本都是难见的。我不催你，我就是……翻得比以前勤。", "The back half is all the hard-to-find ones. I'm not rushing you. I just... turn the pages a lot more often.") },
            // 12 攒到十面旗（2026-12-09）
            new[] { L("十面旗。你知道它们现在管你叫什么吗？", "Ten banners. Do you know what they call you now?"),
                    L("我也不知道，听不懂。可它们说起你的时候，都压低了嗓子。", "Neither do I. Can't understand a word. But when they talk about you, they lower their voices.") },
            // 13 岚潮后：风眼与金光
            new[] { L("我刚发现一件事，得趁墨没干记下来：风眼里的那些家伙，出招前身上亮起金光的那一块，才是能打断势头的软肋。", "Found something worth writing before the ink dries: when those storm-touched beasts wind up, the spot glowing gold is where you can break their momentum."),
                    L("至于大得跟云似的大家伙……它们倒下前，你最后落手在哪一处，往往决定了它留下来哪一截骨血。", "As for the ones as big as clouds... whichever part takes your last blow often decides what relic they leave behind.") },
            // 14 岚潮后：三处旧物
            new[] { L("潮闸镇、编组站、天空岛，三处地方刚托人捎来消息：风眼散干净后，水底的铁锚、废掉的车头、焦黑的旧帆，全都自个儿动起来了。", "Word just came in from Tidegate, Last Shift Yard, and the Sky Islands: once a wind-eye clears, an old anchor, a dead locomotive, and a scorched sail start moving on their own."),
                    L("它们不是野兽，是借风喘气的旧物。路过那几处时，多听听闸伯、余响和浮舟怎么说。", "They aren't beasts—they're old relics breathing on the gale. Listen to Old Zha, Yu Xiang, and Fuzhou when you pass through.") },
            // 15 三岚使全倒：三风指北
            new[] { L("等等——你把潮信、铁信、云信全拿回来了？我刚拿尺子把三处余风偏转的方向画在图上……", "Hold on—you brought back Tide, Iron, and Cloud? I just plotted all three compass drifts on my map..."),
                    L("三条线全汇在北边的望月川！三风俱散，大坝水面上这会儿定立起一道风柱。去看看那片山谷吧。", "All three lines meet at Moonwatch Vale up north! With all three winds scattered, a column of wind must be standing on the dam's water right now. Go see what's in that valley.") },
            // 16 岚君倒下：第二本笔记的句号
            new[] { L("望月川的云真的散了……我刚把第二本笔记合上，最后一页写的还是那句老话：天上有真月亮。", "The clouds over Moonwatch really parted... I just closed my second notebook. The last line says what I always hoped: the real moon is still up there."),
                    L("你要是带回了一截带雷的龙脊，拿去地堡给叮当瞧瞧。往后若还想再听那声龙啸，把三样信物和岚晶凑齐，上工作台打一只召岚铃就行。", "If you kept a thunder-humming length of dragon spine, show it to Dingdang. And if you ever want to hear that dragon roar again, three keepsakes and Storm Crystals craft a Storm Bell at the workbench.") }
        };

        internal const int TopicCount = 17;
        internal static string[][] Topic(int index) { return Topics[index]; }

        // ---------------- 官方任务（五条，一条交了才有下一条） ----------------

        private static readonly string[][] QuestNames =
        {
            L("图鉴的前几页", "The First Few Pages"),
            L("换班的时辰", "Shift Change"),
            L("敲门", "A Knock at the Door"),
            L("不该在那儿的东西", "Things That Shouldn't Be There"),
            L("叫不出名字的那个", "The One Without a Name")
        };

        private static readonly string[][] QuestBodies =
        {
            L("图鉴里我只认得三种，后头全白着。你出门反正要打架，顺手的事：打倒一种，纸上就多一种。凑几页给我看看，我就看看，不抢。",
              "I only know three kinds in that codex. The rest is blank. You're going out there to fight anyway, so: bring one down, and the book gains a page. Show me a few. I'll only look, I promise."),
            L("我蹲了三宿，总算蹲明白了：天一黑，或者天一变脸，出来的就不是白天那拨。我一到晚上就困，一下雨就滑倒。你替我去见见它们。",
              "Three nights of squatting in the grass and I finally get it: after dark, or when the weather turns, it's a different crowd. I fall asleep at night and fall over in the rain. Go and meet them for me."),
            L("每个地方都有一位当家的，窝安在最不好走的角落，边上的草都往外倒。我敲过一回门，它开了。然后我就在这儿了，中间的事不记得。你去敲一个试试？",
              "Every place has someone who runs it, with a nest in the worst corner and the grass all flattened outward. I knocked once. It opened. Then I was here. I don't remember the middle part. Want to try knocking?"),
            L("我单记了一本「不该在那儿的」：会喘气的箱子，天上发红那晚站成一排的，还有一只在半空嗡嗡响、老盯着人看的。写完我自己都不信。你去碰上一个，回来告诉我，我没疯。",
              "I keep a separate notebook: 'shouldn't be there'. Crates that breathe. The ones standing in a row the night the sky went red. Something that hums in mid-air and stares. I don't believe it myself. Go run into one, then come back and tell me I'm not mad."),
            L("风暴区里有一个，我翻遍了书也没找着名字，大伙儿就叫它「口口口口」。它喊一声，风就换个方向。我总觉得外头这些怪事，都是从它那儿起的头。它一倒，风就回不去了，往后哪儿的野兽都更凶。别一个人去。……我是说，别带我去。",
              "There's one in the storm zone I can't find a name for in any book. People just call it 'Koko Koko'. When it calls, the wind changes direction. I've a feeling everything strange out there starts with it. Once it falls, the wind won't turn back, and beasts everywhere get meaner. Don't go alone. ...I mean, don't take me.")
        };

        private static readonly string[][] QuestGoals =
        {
            L("打倒五种不同的野兽", "Bring down five different kinds of beast"),
            L("打倒两种只在夜里或坏天气出来的野兽", "Bring down two kinds that only come out at night or in bad weather"),
            L("找到一处巢穴，打倒里面当家的", "Find a nest and bring down whoever runs it"),
            L("打倒一只「不该在那儿」的家伙", "Bring down one thing that shouldn't be there"),
            L("在风暴区打倒口口口口", "Bring down Koko Koko in the storm zone")
        };

        private static readonly string[][] QuestHints =
        {
            L("草坡、仓库、雪地，哪儿都有。", "Grass slopes, warehouses, snowfields. They're everywhere."),
            L("天黑以后出门，或者挑个下雨天。图鉴里写着它们什么时候出来。", "Go out after dark, or pick a rainy day. The codex says when each one comes out."),
            L("走近过的巢穴，地图上会留个记号。", "Once you've been close to a nest, it stays marked on your map."),
            L("会喘气的箱子、赤月夜里的那一群、半空嗡嗡响的那只，都算。", "A breathing crate, anything from a red-moon night, or the one humming in mid-air. Any of them counts."),
            L("风暴最大的地方。", "Where the storm is strongest.")
        };

        private static readonly string[][] QuestAccepted =
        {
            L("去吧去吧。脚印别踩花了，我还要量。", "Off you go. Don't scuff the footprints, I still have to measure them."),
            L("带件雨衣。……我的借你？算了，我的破了。", "Take a raincoat. ...Want mine? Never mind, mine has holes."),
            L("敲三下。我上次敲了两下，可能是礼数不够。", "Knock three times. I knocked twice. Maybe that was the problem."),
            L("看见箱子先问声好。", "If you see a crate, say hello first."),
            L("把伞收好。那儿的风认伞。", "Fold your umbrella. The wind out there recognises umbrellas.")
        };

        private static readonly string[][] QuestDone =
        {
            L("五页！你看这只的脚，内八！我猜对了，我就说是内八！", "Five pages! Look at this one's feet, pigeon-toed! I was right! I said pigeon-toed!"),
            L("原来雨里那只长这样。我摸黑画的，把它画成了一把伞。", "So that's what the rainy one looks like. I sketched it in the dark. I'd drawn an umbrella."),
            L("它开门了？还聊了几句？……哦，是打了几下。那也算聊。", "It opened? You had a chat? ...Oh, a fight. That counts as a chat."),
            L("我没疯！我这就去告诉他们。……算了，他们也不信你。", "I'm not mad! I'm going to go and tell them. ...Never mind. They won't believe you either."),
            L("倒了？真倒了？那风怎么还在响……你先坐，这事没完，我得再开一本。", "It fell? Really? Then why is the wind still... Sit down. This isn't over. I need a new notebook.")
        };

        private static string Pick(string[] line) { return L10n.T(line[0], line[1]); }
        internal static string QuestName(int i) { return Pick(QuestNames[i]); }
        internal static string QuestBody(int i) { return Pick(QuestBodies[i]); }
        internal static string QuestGoal(int i) { return Pick(QuestGoals[i]); }
        internal static string QuestHint(int i) { return Pick(QuestHints[i]); }
        internal static string QuestAccept(int i) { return Pick(QuestAccepted[i]); }
        internal static string QuestFinish(int i) { return Pick(QuestDone[i]); }
        internal static string QuestLater { get { return L10n.T("等等，我本子掉了。过会儿再说。", "Hold on, I dropped my notebook. Ask me in a bit."); } }
        internal static string QuestNotYet { get { return L10n.T("还没见着吧？你眼睛没放光。", "You haven't met it yet, have you? Your eyes aren't shining."); } }

        // ---------------- 基地底下那一层 ----------------

        /// <summary>头一回聊天就说；以后想下去，按他身上的「百兽厅」。</summary>
        internal static readonly string[][] HollowInvite =
        {
            L("等等，先别说话。你听，地板底下是不是有谁在打呼噜？", "Wait, hush. Listen. Is someone snoring under the floor?"),
            L("基地底下还有一层，图纸上没画。我头一回是掉下去的。", "There's another level under this base. It isn't on the plans. The first time, I fell into it."),
            L("我把见过的、听说过的，都照原样摆在那儿了。走，带你看。", "Everything I've seen or heard of, I've set out down there, just as they are. Come on, I'll show you.")
        };

        internal static string HollowTitle { get { return L10n.T("下百兽厅看看？", "Head down to the Beast Hall?"); } }
        internal static string HollowPlace { get { return L10n.T("百兽厅", "The Beast Hall"); } }
        internal static string HollowBody { get { return L10n.T("考古学家陪你一起下去。想回来的时候，跟考古学家说一声。", "The archaeologist goes down with you. Say the word when you want to come back."); } }
        internal static string HollowConfirm { get { return L10n.T("下去看看", "Go down"); } }
        internal static string HollowCancel { get { return L10n.T("改天吧", "Some other day"); } }

        internal static string[] HollowArrival(bool been)
        {
            return been
                ? new[] { L10n.T("到了。……咦，谁动过我的椅子？", "Here we are. ...Hey, who moved my chair?") }
                : new[]
                {
                    L10n.T("站稳。头晕是正常的，我头一回吐了。", "Steady. Dizzy is normal. I threw up my first time."),
                    L10n.T("黑的那些你还没碰上过。碰过的那些，醒着呢。", "The dark ones you haven't met yet. The ones you have... they're awake.")
                };
        }

        internal static readonly string[][] MyriadSeen = { L("看这块檐瓦，爪印从瓦沟一路爬到脊上。咦，这里还有根飞羽，羽尖上也沾着瓦灰！", "See these claw marks? All the way from the gutter to the ridge. Oh, and a flight feather! Tile dust on the tip too!") };
        internal static readonly string[][] MyriadChoices = { L("说说那座没边的楼。", "Tell me about the house with no edges."), L("改天吧", "Some other day") };
        internal static readonly string[][] MyriadSurvey = { L("量地人那三张纸我刚摊桌上，刚卷袖子又抖出半截粉笔，跟我桌角那截一般长！……别笑了，刚才我回头时，分明看见镜子里那个我还没来得及转过头。真吓人，快帮我收起来。", "Laid the surveyor pages on my desk, rolled up my sleeve, and another half-stick dropped out matching mine chip for chip! ...Stop laughing. When I looked away just now, the reflection took half a second too long to turn with me. Put those away.") };

        internal static readonly string[][] HollowLeaveAsk = { L("看够了？我是看不够。", "Seen enough? I never do.") };
        internal static string[][] HollowLeaveChoices(bool soundOn)
        {
            return new[] { L("回基地", "Back to base"), L("再看看", "Keep looking"),
                soundOn ? L("让厅里静一静", "Quiet the hall") : L("听听厅里的声音", "Listen to the hall") };
        }
        internal static string HollowMissed { get { return L10n.T("没去成。……洞口塌了，得重新挖。", "We never got there. ...The way down caved in. I'll have to dig again."); } }
        internal static string HollowReturned { get { return L10n.T("到了。……这是谁的床底下？", "Here we are. ...Whose bed is this?"); } }

        private static readonly string[][] Unknown =
        {
            L("这只我只见过影子。影子还跑了。", "I've only seen this one's shadow. The shadow ran off."),
            L("听说的。说的人当时在哭。", "Hearsay. The person telling me was crying."),
            L("轮廓准，别的都是我猜的。", "The outline's right. The rest is guesswork."),
            L("你要是碰上它，替我看看它几根脚趾。", "If you meet it, count its toes for me."),
            L("这只挪过窝。我没动它，它自己挪的。", "This one's moved. I didn't touch it."),
            L("先别给它起名，它会当真。", "Don't name it yet. It'll take it seriously."),
            L("黑着脸也挺好看的，是不是？", "Handsome even when it's all shadow, isn't it?"),
            L("这儿我留了个空，等你回来告诉我。", "I left this one blank. Tell me when you get back.")
        };

        private static readonly string[][] Met =
        {
            L("{0}！你看它站得多精神。", "{0}! Look at that posture."),
            L("{0}，你打过它。它好像也记得。", "{0}. You've fought it. I think it remembers."),
            L("{0}的脚印我能认出来，别的我都认错。", "{0}: the one footprint I always get right."),
            L("别逗它。……好吧，逗一下。", "Don't tease it. ...Fine, just a little."),
            L("我夸过{0}一回，它脸红了。也可能是气的。", "{0} - I complimented one once. It blushed. Or it was furious."),
            L("{0}吃得比我好。", "{0}: eats better than I do."),
            L("这只醒着的时候，我都不敢打哈欠。", "When this one's awake I don't dare yawn."),
            L("{0}昨晚学我说话来着。", "{0} - caught them doing impressions of me last night.")
        };

        private static readonly string[][] MetLair =
        {
            L("{0}。我在它家门口站过，站了有一眨眼那么久。", "{0}. I stood at its door once. For about a blink."),
            L("小声点，这是它们那儿当家的。", "Keep it down. That's the head of the household."),
            L("你居然敲过它的门。我本子都没敢翻到那一页。", "You actually knocked on its door. I was scared to open that page.")
        };

        private static readonly string[][] MetRare =
        {
            L("{0}！我追了多久你知道吗？你不知道，我也忘了。", "{0}! Do you know how long I chased it? No? Neither do I."),
            L("好看吧？它知道。", "Pretty, isn't it? It knows."),
            L("站远点看。近了它嫌你挡光。", "Stand back a bit. You're in its light.")
        };

        private static readonly string[][] MetMimic =
        {
            L("这不是我的箱子。我的箱子不看我。", "That's not my crate. Mine doesn't look at me."),
            L("我在它身上放过一杯茶。茶没了，杯子也没了。", "I once set a cup of tea on it. No more tea. No more cup.")
        };

        /// <summary>走到一只跟前说的一句。家族名只在打倒过以后报。</summary>
        internal static string Remark(BestiaryFamily family, bool known, bool zh, int turn)
        {
            string[][] pool = !known ? Unknown
                : family.Slot == BestiarySlot.Lair ? MetLair
                : family.Slot == BestiarySlot.Rare ? MetRare
                : family.Slot == BestiarySlot.Mimic ? MetMimic : Met;
            string[] line = pool[turn % pool.Length];
            return string.Format(line[zh ? 0 : 1], zh ? family.NameCN : family.NameEN);
        }

        private static readonly string[][] StormUnknown =
        {
            L("这艘船自己走上来的。我没请它。", "This boat walked in on its own. I didn't invite it."),
            L("时刻表上没有这趟车。我问过站台，站台没吭声。", "This train isn't on the timetable. I asked the platform. It didn't answer."),
            L("风一停它就抬头。咱们小声点。", "It looks up whenever the wind stops. Quietly, now."),
            L("别往下看。……好吧，你已经看了。", "Don't look down. ...All right, you already did.")
        };

        private static readonly string[][] StormMet =
        {
            L("沉锚！锚上那道新印子，是你留的吧？", "Sunken Anchor! That fresh dent in the anchor is yours, isn't it?"),
            L("脱轨。它见了你，往后挪了半个轮子。", "Derailed. It saw you and rolled back half a turn."),
            L("长帆把翅膀收了收，给你让路呢。", "Longsail tucked its wings in a little. It's making room for you."),
            L("岚君在底下转圈。你一来，它就转得慢些。", "The Stormlord is circling down there. It slows down when you're here.")
        };

        /// <summary>岚潮来的四位跟前说的一句：沉锚、脱轨、长帆、岚君。</summary>
        internal static string StormRemark(int who, bool known)
        {
            string[] line = (known ? StormMet : StormUnknown)[who];
            return L10n.T(line[0], line[1]);
        }

        // ---------------- 图鉴 ----------------

        internal static string NotedSeal { get { return L10n.T("手记", "NOTED"); } }
        internal static string NotedCard { get { return L10n.T("考古学家记的", "From the archaeologist"); } }
    }
}
