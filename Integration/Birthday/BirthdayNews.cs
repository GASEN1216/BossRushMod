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
            return pick == 0
                ? L10n.T("听说有人在偷偷挂灯笼，红的。",
                    "Heard someone's been quietly hanging lanterns. Red ones.")
                : L10n.T("今天谁在烤东西？满屋子都是甜味。",
                    "Who's baking today? The whole place smells sweet.");
        }
    }
}
