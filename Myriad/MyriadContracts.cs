namespace BossRush
{
    // 文本总表 §6，Q01 至 Q14。只在居民委托交付时发钱和物品；其余权益按交付事实读取。
    internal sealed class MyriadCommission
    {
        internal readonly int Id, Resident, Money, Item;
        internal readonly string TitleZh, TitleEn, DescZh, DescEn, GoalZh, GoalEn, OfferZh, OfferEn,
            WaitZh, WaitEn, TurnZh, TurnEn, RewardZh, RewardEn;
        internal MyriadCommission(int id, int resident, int money, int item,
            string titleZh, string titleEn, string descZh, string descEn, string goalZh, string goalEn,
            string offerZh, string offerEn, string waitZh, string waitEn, string turnZh, string turnEn,
            string rewardZh, string rewardEn)
        {
            Id = id; Resident = resident; Money = money; Item = item;
            TitleZh = titleZh; TitleEn = titleEn; DescZh = descZh; DescEn = descEn;
            GoalZh = goalZh; GoalEn = goalEn; OfferZh = offerZh; OfferEn = offerEn;
            WaitZh = waitZh; WaitEn = waitEn; TurnZh = turnZh; TurnEn = turnEn;
            RewardZh = rewardZh; RewardEn = rewardEn;
        }

        internal int GoalBit { get { return 1 << (Id - MyriadQuestRun.Start); } }

        internal bool GrantsService
        {
            get { return Id == 590401 || Id == 590402 || Id == 590403 || Id == 590404 || Id == 590410; }
        }
    }

    internal static class MyriadContracts
    {
        internal static readonly string[] Residents =
        {
            "myriad_qiu", "myriad_fulai", "myriad_laolu", "myriad_chen", "myriad_yan", "myriad_dengpo", "myriad_huang", "myriad_laolou", "myriad_que", "myriad_chai"
        };
        internal static readonly MyriadCommission[] Rows =
        {
            new MyriadCommission(590400, 5, 1500, BossRushItemIds.MyriadLampOil,
                "一直往东", "Due East",
                "灯婆说檐上的路是缝死的，点了灯往东跑，照样撞见自己刚点的火苗。她想确认这回火里头有没有多出一张脸。", "Granny Lantern swears the roof is stitched shut. Light a lamp, walk east, and you meet your own flame again. She wants to know if an extra face stares out of it.",
                "点亮一盏檐门的灯，一直往东走回那盏灯。", "Light a lantern at an Eaves Gate and keep going east until you reach it again.",
                "我腿脚不利索，你替我往东绕一圈。要是看见灯火里站着个跟你一般高的影子，记得别眨眼。", "My knees are shot. Take a lap east for me. If a silhouette your exact height stands inside the flame, try not to blink.",
                "灯芯挑短点，火太旺，怕它自己钻出来跟你打招呼。", "Trim the wick short. Too big a flame and it might crawl out to say hello.",
                "没多出脸？哦，那大概是它这会儿躲在你背上了。油拿好。", "No extra face? Must be riding on your back right now, then. Here is the oil.",
                "灯油和钱", "Lamp Oil and cash"),
            new MyriadCommission(590401, 2, 0, 0,
                "就差一把火", "A Spark Away",
                "老炉的炭房又长腿跑了。没有那股子烟味儿，他说炉子里老冒出湿漉漉的头发响。", "Old Lu's Charcoal Shed walked off again. Without real smoke, he swears wet hair crackles inside the forge.",
                "把炭房挪到铁匠铺旁边。", "Move the Charcoal Shed next to the Smithy.",
                "光有钳子没炭怎么打铁？替我把炭房推过来，顺便看看门后头有没有塞着上回那个你。", "Tongs are useless without charcoal. Slide that shed over here and check behind the door for the last you.",
                "要黑炭，别铲灶膛里那些烧白了的骨灰。", "Bring proper charcoal. Keep that pale ash out of my forge.",
                "呼，烧起来了！总算压住那股怪响。下回甲裂了拿来，免费给你焊平。", "Ha, roaring now! Finally drowned out that crackling. Next dented plate is on the house.",
                "免费补一次耐久上限", "One free max durability restoration"),
            new MyriadCommission(590402, 0, 0, 0,
                "今晚唱戏", "A Show Tonight",
                "秋娘怀疑隔壁那几个赖账的根本不是人。把戏台推到客栈边上，趁它们看戏入神，赶紧摸空隔壁三间屋。", "Qiu suspects the deadbeats next door are not quite human. Slide the Stage beside the Inn and loot three neighboring rooms while they stare at the show.",
                "把戏台挪到客栈旁边，趁开戏搜完隔壁三间屋。", "Move the Stage next to the Inn and finish searching three neighboring rooms during the show.",
                "那几位欠账从不眨眼，偏偏最爱看戏。把戏班拉来糊弄住它们，替我翻翻它们藏了谁的私房钱。", "They never blink, yet they can't resist a good show. Pull the stage over to distract them and see whose stash they are hoarding.",
                "前排凳子我擦亮了，坐上去可别回头数后排有几张脸。", "Wiped down the front row. Once you sit, don't turn around to count the faces in back.",
                "嘿，翻出来的全是你自己早先丢的钱嘛！下回柜台多给你留一枚鼓令。", "Hah, every coin you dug up was yours to begin with! I'll stash an extra token under the counter.",
                "以后每趟客栈多卖一枚鼓令", "One extra Drum Token for sale at the inn each visit"),
            new MyriadCommission(590403, 4, 0, 0,
                "画不完的图", "Out of Paper",
                "小砚越画越发毛，楼里总多出画纸上没有的房间。一趟跑遍 30 间不同的屋，帮他数清哪几间是偷偷长出来的。", "Yan keeps finding rooms that are not on his blueprint. Hit 30 different rooms in one trip and help him spot which ones sprouted overnight.",
                "一趟走进 30 间不同的屋子。", "Enter 30 different rooms in one visit.",
                "我刚又画出两张一模一样的桌子，缺的那条腿连豁口都对得上！你替我多跑几间，认准别被它换了位置。", "Just drew the exact same table twice, splinters and all! Run through enough rooms to tell me which ones keep moving.",
                "门框上有血手印那几间我早就画过啦，别又数重咯。", "Already sketched the ones with bloody doorframes. Don't double-count them.",
                "原来全都是多出来的呀，怪不得纸永远不够用。往后给你画一排只收半价。", "So every extra one really did grow on its own. No wonder I run out of paper. Half price for your maps from now on.",
                "以后画一排只收半价", "Half price to draw a row or column"),
            new MyriadCommission(590404, 8, 0, 0,
                "鸟回来了", "Home to Roost",
                "小雀笼里的鸟总想往南飞，好像记得某扇真门在哪。这回换你提着笼子绕南边走满一圈。", "Que's bird insists on heading south, as if it remembers a real door. Walk a full southern circuit carrying the cage yourself.",
                "提着鸟笼往南走满一圈，回鸟房放鸟。", "Carry the cage a full circuit south, then release the bird in the Aviary.",
                "它老骂你绕远路，这回你拎着它走一圈南边，叫它亲眼瞧瞧假门长什么样。", "It swears you love getting lost. Carry it south for a full lap and let it see the fake doors up close.",
                "笼子抬高点，它在里头学着你念叨刚才那个出口是假的呢。", "Hold the cage high. It's repeating your voice about the fake exit.",
                "回来啦！好家伙，鸟儿记下路了。往后放鸟领你找真门，不要钱。", "Back in one piece! Good, it learned the real route now. Free bird guides from here on.",
                "以后放鸟免费", "Free bird guides from now on"),
            new MyriadCommission(590405, 7, 0, BossRushItemIds.MyriadEaveBellBlueprint,
                "三更以后", "After the Third Watch",
                "老漏听见更夫走路拖着左脚，越听越觉得像你上次崴脚的步子。站在原地等他绕一圈回来确认。", "Old Lou swears the watchman drags his left foot just like you did after a bad landing. Stay put and see him come back around.",
                "站在同一处，看同一个更夫走过两次。", "Stay in one spot and watch the same watchman pass twice.",
                "听见梆子响没？拖左脚那位，待会儿绕回来你替我瞅一眼，他脚上穿的是不是你丢的那双破鞋。", "Hear that clapper? The one dragging his left foot. When he circles back, check if those are your missing boots.",
                "别跟着走，一跟，他就发现自己在绕圈咯。", "Stay put. Follow him and he realizes he is looping.",
                "两只鞋底全是你那尺码？行吧，这局我认输。这张檐铃蓝图归你了。", "Both soles in your exact size? Fair enough, I lose. Take this Eave Bell blueprint.",
                "檐铃蓝图", "Eave Bell Blueprint"),
            new MyriadCommission(590406, 3, 0, BossRushItemIds.MyriadHundredDrawersBlueprint,
                "第一百零一味", "The Hundred and First Ingredient",
                "陈三味说百斗先生的药柜里冒出一股子熟火药味，怀疑他把你上次没打完的子弹也当药材锁起来了。", "Chen smells gunpowder inside the Cabinet Master's herb drawers and thinks your leftover ammo is getting bottled up as medicine.",
                "抢在百斗先生之前拉开三只抽屉。", "Beat the Cabinet Master to three drawers.",
                "他找我拿的都是安神草，怎么抽屉一开噼里啪啦冒火星？替我抢先拉开三只看看。", "All he buys from me are herbs, yet the drawers spit sparks. Beat him to three drawers and see what is inside.",
                "别凑太近闻，上回有个你半张脸都熏成灶灰了。", "Keep your beak back. The last you got half his face singed black.",
                "连火药和指甲盖都往药格里塞，真是个疯子。蓝图给你，快别提了。", "Gunpowder and loose fingernails in an herb cabinet. Lunatic. Take the blueprint and spare me the rest.",
                "百斗匣蓝图", "Hundred Drawers Blueprint"),
            new MyriadCommission(590407, 6, 0, 0,
                "影子里的人", "Figures in the Paper",
                "黄先生想排一出隔窗暗杀戏：灯一灭，窗纸上多出来的那道影子到底是谁的？", "Mr. Huang is scripting a shadow ambush: shoot out the lamp and see whose silhouette still lingers on the paper.",
                "打灭一盏灯，隔着纸窗打倒两名敌人。", "Shoot out a lamp, then take down two enemies through paper windows.",
                "听说你在黑灯瞎火里也能隔纸打中人？替我演一出，看看倒下的到底是不是你自己。", "They say you can hit through paper in the pitch dark. Put on a show and see if the body on the other side is yours.",
                "灯灭之前先数数纸上有几双手，灭完可别多出来一只。", "Count the hands on the paper before the lamp dies. Pray there isn't an extra one after.",
                "漂亮！这出《影子里的人》绝了，那支《开戏》的曲儿我放到你点唱机里咯。", "Magnificent! Figures in the Paper is a hit. Slipped \"Curtain Up\" into your jukebox.",
                "点唱机曲目《开戏》", "Jukebox track \"Curtain Up\""),
            new MyriadCommission(590408, 1, 1500, BossRushItemIds.MyriadHotMeal,
                "别让他们见面", "Keep Them Apart",
                "双门厅那对门神老吵谁才是正脸。福来端着汤在门口转晕了，求你敲鼓把俩人劈开各打各的。", "The Gate Guardians keep bickering over who is the real face. Fulai got dizzy running soup between them and wants them split into separate rooms.",
                "把两位门神分到两间屋，各打倒一个。", "Separate the Gate Guardians and defeat each in a different room.",
                "左边骂右边冒牌，右边骂左边盗版，站一块儿硬得像铁门！帮我把俩人隔开收拾了。", "Left calls Right a fake, Right calls Left a bootleg, and together they block the hall like iron! Split them up and take them down.",
                "千万别让他俩照镜子，不然没准变出四个来。", "Whatever you do, keep them away from mirrors or we might get four.",
                "舒坦！这碗汤还烫嘴呢，给你留了一份，放心，里头没泡袖扣。", "Relief! Soup is still hot. Saved you a bowl, promise there are no cufflinks floating in it.",
                "钱和补给", "Cash and supplies"),
            new MyriadCommission(590409, 2, 0, BossRushItemIds.MyriadWoodenFaceBlueprint,
                "看着它", "Keep Watching",
                "木头人咔哒咔哒走起来，关节响得跟老炉膝盖一个调子。打倒三个，千万别让木手抱住你的脖子。", "The Wooden Figures click along in exact rhythm with Old Lu's bad knee. Take down three without letting those hands grab you.",
                "打倒三个木头人，一次也别让它们抓住。", "Defeat three Wooden Figures without getting grabbed.",
                "那铜钉是我打的，可一到半夜它们就在廊里学我叹气。帮我敲碎三个，别叫它们摸着你的脸。", "I forged those brass pins, yet at midnight they sigh down the hall in my voice. Smash three for me and keep your face clear.",
                "盯紧了它就装死，一转身，脚后跟就离你半寸咯。", "Watch it and it plays dead. Look away and it's half an inch off your heels.",
                "没松钉？好家伙，原来真拿我的关节声当铃铛使了。蓝图拿走吧。", "No loose pins? So they really were copying my knees. Here, take the blueprint.",
                "木头人面具蓝图", "Wooden Face Blueprint"),
            new MyriadCommission(590410, 9, 0, 0,
                "我自己走", "On My Own Two Feet",
                "阿柴关久了，不信井底再往下还能掉回天上。带他一起跳一回，看看他是不是真能离开这间屋。", "Locked up too long, Chai refuses to believe falling out the Depths drops you back onto the roof. Jump with him once to prove it.",
                "和阿柴从井底一起跳下，落回檐上。", "Jump from the Depths with Chai and land back on the Rooftops together.",
                "他们笑我长在牢房里了，走不出去。你敢不敢跟我从井底往亮处跳？摔碎了算我的。", "They laugh and say I'm bolted to this cell. Dare you to jump into the light below the Depths with me? If I shatter, it's on me.",
                "松手，我自己走。你要是在半空化了，我可不接。", "Let go, I can walk. If you dissolve midair, I'm not catching you.",
                "真掉回屋顶了！痛快！往后门一咳我就给你顶开，不用再费劲凑屋子了。", "Right back onto the tiles! Ha! Next time just cough outside and I'll shove the door open myself.",
                "以后不用合屋也能打开牢房", "Open the jail without joining rooms from now on"),
            new MyriadCommission(590411, 0, 0, 0,
                "四个角", "Four Corners",
                "秋娘收了张方桌，非要在檐上拼出完整四角院才肯摆。她说桌边四张凳子，其实一直坐着自己。", "Qiu insists on completing Four Corners Court on the roof before setting out her square table. She swears she keeps seeing herself seated in all four chairs.",
                "合上四角屋的四条缝。", "Join all four seams of the Corner Rooms.",
                "院子老缺一角，端碗都站着吃。帮我把四道缝全合上，哪怕分几趟也成，桌子摆正了好请客。", "Always a corner missing, so somebody eats standing up. Join all four seams across whatever visits it takes so we can seat the table right.",
                "还缺的缝不急，反正楼里的人哪儿也跑不掉。", "No rush on the last seams. Nobody in this house is going anywhere anyway.",
                "放正中咯。来坐吧，对面的凳子……算了，你最好别问那是给谁留的。", "Dead center. Have a seat. Just... don't ask who the chair across from you is reserved for.",
                "四角院里一张桌子", "A table in Four Corners Court"),
            new MyriadCommission(590412, 5, 0, BossRushItemIds.MyriadHotMealRecipe,
                "晒被子", "Quilts in the Sun",
                "灯婆说楼里的被子总捂不热，像是压着凉透了的人。把三间不同的屋子推进日头格，帮她烘一烘。", "Granny Lantern complains the quilts never stay warm, like someone cold just left them. Slide three different rooms into the Sunlit Square to air them out.",
                "把三间不同的屋子挪进日头格。", "Move three different rooms into the Sunlit Square.",
                "屋子太潮，连枕头底下的手印都发霉了。替我推进太阳里晒三间，散散那股闷味儿。", "Everything is damp enough that the handprints under the pillows are molding. Slide three rooms into the sun to clear the chill.",
                "晒热了就拿出来，别晒化了。", "Pull them out once they warm up. Don't let them melt.",
                "暖和多了，没那股潮气了。这张热饭方子给你，多吃一口热乎的才不容易裂。", "Much warmer now. Take this Hot Meal recipe. Full stomach keeps you from cracking apart.",
                "热饭配方", "Hot Meal Recipe"),
            new MyriadCommission(590413, 6, 0, 0,
                "今天轮到谁", "Whose Turn Today?",
                "自从那回门牌长出你的名字，楼里四十七户便学会了轮流上楼敲鼓。黄先生还在咧嘴看戏，托你贴纸门听听今儿轮到谁当班。", "Ever since your name grew across that doorplate, the forty-seven households have taken turns drumming upstairs. Grinning away, Mr. Huang wants to know who has drum duty today.",
                "挂上门牌后，去听一次四十七户轮流敲的鼓。", "After hanging the doorplate, listen to the forty-seven households take their turns at the drum.",
                "自从你那回挂上门牌，鼓楼那位便松了手，这几日都是四十七户轮着上楼砸鼓。顺路贴纸门听一耳朵，今天接班的是哪位倒霉蛋？", "Ever since you hung that plate, the old man in the tower has stepped back and the forty-seven households take turns with the sticks. Put an ear to the paper door and tell me who got stuck with duty today.",
                "去听听呗，耳朵贴上去就行。听见什么，回来讲给我听。", "Go have a listen, ear right up against it. Whatever you hear, come tell me.",
                "哦，原来轮到它啦。行吧，这面小鼓送你摆基地桌子上，夜里它要是自己响了一声，可别怪风大。", "Aha, its turn today. Here, stick this little drum on your desk back home. If it taps itself tonight, don't blame the draft.",
                "能摆在基地的小鼓", "A small drum for your base"),
        };

        internal static MyriadCommission ForFact(NpcQuestFact fact)
        {
            int index = fact - NpcQuestFact.MyriadSide;
            return (uint)index < Rows.Length ? Rows[index] : null;
        }

        internal static void Append(System.Collections.Generic.List<NpcQuestDef> entries)
        {
            var lengths = new int[Residents.Length];
            foreach (var row in Rows)
            {
                entries.Add(new NpcQuestDef
                {
                    Chain = NpcQuestCatalog.FirstMyriadChain + row.Resident, Index = lengths[row.Resident]++,
                    QuestId = row.Id, GiftTypeId = row.Item, Money = row.Money,
                    NameZh = row.TitleZh, NameEn = row.TitleEn, GoalZh = row.GoalZh, GoalEn = row.GoalEn,
                    BodyZh = row.DescZh + "\n\n" + row.RewardZh, BodyEn = row.DescEn + "\n\n" + row.RewardEn,
                    AcceptZh = row.OfferZh, AcceptEn = row.OfferEn, FinishZh = row.TurnZh, FinishEn = row.TurnEn,
                    Facts = new[] { NpcQuestFact.MyriadSide + (row.Id - MyriadQuestRun.Start) }, FactGoals = new[] { 1 }
                });
            }
        }

        internal static MyriadCommission Find(int id)
        {
            int index = id - MyriadQuestRun.Start;
            return (uint)index < Rows.Length ? Rows[index] : null;
        }

        internal const string CarryZh = "提起鸟笼", CarryEn = "Pick up the birdcage";
        internal const string ReleaseZh = "把鸟放回鸟房", ReleaseEn = "Release the bird in the Aviary";
    }
}
