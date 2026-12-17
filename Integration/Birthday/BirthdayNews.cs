// ============================================================================
// BirthdayNews.cs - 生日活动周里 NPC 偶尔说的一句见闻
// ============================================================================
// 接点与百兽志见闻相同：NPCDialogueSystem.GetDialogue（叮当、羽织、常驻鸭子 NPC 的问候 / 闲聊）
// 和阿稳的随机气泡各问一次 TryNpcLine，排在百兽志见闻前面。
// 2026-12-09 owner：只写见闻，不点破是谁的生日；口吻跟人设（叮当自称「叮当」，钟守只在铜牌上写字）。
// ============================================================================

using System;

namespace BossRush
{
    internal static class BirthdayNews
    {
        /// <summary>活动周里，每次问候 / 闲聊有这么大的机会换成一句见闻。</summary>
        private const float LineChance = 0.35f;

        /// <summary>这位 NPC 这次要不要说一句活动周的见闻；不说返回 null。</summary>
        internal static string TryNpcLine(string npcId)
        {
            try
            {
                if (!BirthdayCalendar.FestivalNow) return null;
                if (UnityEngine.Random.value >= LineChance) return null;
                return Line(npcId, UnityEngine.Random.Range(0, 2));
            }
            catch (Exception) { return null; }
        }

        private static string Line(string npcId, int pick)
        {
            if (npcId == GoblinAffinityConfig.NPC_ID)
            {
                return pick == 0
                    ? L10n.T("一早就有股奶油味，叮当翻遍了铺子也没找到是谁在烤蛋糕！",
                        "There's been a smell of cream since morning. Dingdang searched the whole shop and still can't find who's baking!")
                    : L10n.T("有人托叮当打一根小小的铁蜡烛，说是送人的。叮当问送谁，人家不说！",
                        "Someone asked Dingdang to forge a tiny iron candle as a present. Dingdang asked who it's for. They wouldn't say!");
            }
            if (npcId == NurseAffinityConfig.NPC_ID)
            {
                return pick == 0
                    ? L10n.T("今天医务室门口多了一束花，没写名字。",
                        "There's a bunch of flowers outside the infirmary today. No name on it.")
                    : L10n.T("有人来讨了一卷绷带，说要拿去扎蝴蝶结。",
                        "Someone came by for a roll of bandage. Said it was for tying a bow.");
            }
            if (npcId == BestiaryNews.CourierNpcId)
            {
                return pick == 0
                    ? L10n.T("这几天的包裹特别多，好几个都系着彩带。",
                        "Lots of parcels these days, and a few are tied with ribbon.")
                    : L10n.T("有个包裹上写着「务必十六号前送到」，我一路跑着送的。",
                        "One parcel said \"Must arrive by the 16th.\" I ran the whole way.");
            }
            if (npcId == BestiaryNews.BellkeeperNpcId)
            {
                return L10n.T("（他在铜牌上写：这几天的钟，敲得轻快些。）",
                    "(He writes on his brass plate: The bells ring a little lighter these days.)");
            }
            if (npcId == "tidegate_zhabo")
            {
                return pick == 0
                    ? L10n.T("外海今天水色稳，船上那群家伙居然偷偷在甲板上架了个烤架，香得我都闻见了。",
                        "Water's calm out past the jetty today. Even that lot out on the boat snuck a grill onto the deck--smelled it all the way here.")
                    : L10n.T("有人顺潮漂来一截挂着红布条的浮木，大概是镇上哪户在讨个好彩头。",
                        "A piece of driftwood with a red ribbon washed past on the tide. Somebody upstream must be marking a good day.");
            }
            if (npcId == "sky_qinghe")
            {
                return pick == 0
                    ? L10n.T("今天早上多揉了点面，等会儿想给船上带几个热馒头。别问是谁过好日子，沾沾喜气就是了。",
                        "Kneaded extra dough this morning for the next boat in. Don't ask whose special day it is--a little cheer never hurts.")
                    : L10n.T("风里都是烤面包的甜味，连棚架上的青穗都像精神了几分。",
                        "There's a warm smell of baking in the wind today. Even the greenears on the trellis look perkier.");
            }
            if (npcId == "sky_weibai")
            {
                return pick == 0
                    ? L10n.T("这几天东边的风铃调了回音，听着比平时明快些，像在替谁贺喜。",
                        "Tuned the east chimes a touch brighter these past few days. Feels right, somehow.")
                    : L10n.T("刚修好一盏小铜灯，灯罩上贴了片剪纸，风一转就照出暖黄的影儿。",
                        "Just finished a small brass lamp with a paper cutout inside. Spins a warm shadow in the breeze.");
            }
            if (npcId == "sky_fuzhou")
            {
                return pick == 0
                    ? L10n.T("码头那头系了根红绳，过路跑船的都多看两眼，说是图个顺风顺水。",
                        "Somebody tied a red cord to the jetty post. Every boat hand passing by stops to admire it for luck.")
                    : L10n.T("今天舱里的货物都绑得齐齐整整，大伙儿连招呼声都比平时响亮。",
                        "Everything in the hold got stowed extra neat today, and folks are calling out louder than usual.");
            }
            if (npcId == "sky_miantai")
            {
                return pick == 0
                    ? L10n.T("晾药苔时顺手多摘了把干花束在门框边，屋里头没那么一股苦药味了。",
                        "Picked a small bundle of dried blossoms while airing the moss and hung it by the door. Takes the edge off the bitter herbs.")
                    : L10n.T("药臼洗得干干净净，今天倒有人托我配了点带桂香的安神散。",
                        "Scrubbed the mortar extra clean today--someone actually asked for a calming powder with sweet osmanthus.") ;
            }
            if (npcId == "sky_zheling")
            {
                return pick == 0
                    ? L10n.T("寺里扫地的老人托人捎来一包新茶，说这几日山风暖，该喝点甜口的。",
                        "The old sweeper from the temple sent down a packet of fresh tea. Said the wind's warm enough for something sweet.")
                    : L10n.T("石阶缝里的野花不知什么时候全开了，站这儿守着倒也没那么冷清。",
                        "Wildflowers between the stone steps opened up while I wasn't looking. Makes standing watch a little less quiet.");
            }
            return pick == 0
                ? L10n.T("听说有人在偷偷挂灯笼，红的。",
                    "Heard someone's been quietly hanging lanterns. Red ones.")
                : L10n.T("今天谁在烤东西？满屋子都是甜味。",
                    "Who's baking today? The whole place smells sweet.");
        }
    }
}
