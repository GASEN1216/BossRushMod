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
                "把扎口麻袋原样送到老街当铺。", "Take the tied sack to the Old Street pawnshop unopened.",
                "送到就好。别问货是哪来的。", "Good. Best not ask where it came from.");
            Side(entries, 590301, 1, 47, "徒弟的饭盒", "An Apprentice’s Lunch",
                "把铝饭盒放进测月站宿舍楼的三号柜。", "Leave the lunch tin in locker three at the observatory dormitory.",
                "三号柜。他还用着呢。", "Locker three. He still uses it.");
            Side(entries, 590302, 1, 31, "最后一窑", "The Last Firing",
                "到化验室和老中控室找齐三张旧生产记录。", "Find three production sheets in the lab and the old control room.",
                "……", "...");
            Side(entries, 590303, 2, 16, "档案卡", "Index Cards",
                "从兽栏门上取回三张档案卡。", "Collect three index cards from the pen gates.",
                "爪印都对上了。它们来自三个地方。", "The prints match. Three different places.");
            Side(entries, 590304, 2, BestiaryItemIds.Material(3, BestiaryItemIds.MaterialCommon), "高档栏", "The Last Pen",
                "放出高档栏里的兽，让它活着回到林子里。", "Let the animal in the last pen return to the forest alive.",
                "林子里有它的路。", "It knows its way through the woods.");
            Side(entries, 590305, 3, 70, "药钱", "The Medicine Bill",
                "把钱袋交到老街集市孙婆手里。", "Deliver the purse to Granny Sun at the market.",
                "这笔账，算是清了。", "That settles my account.");
            Side(entries, 590306, 4, 140, "进货", "Restocking",
                "从水泥厂磅房或守备营找来两只弹药箱。", "Fetch two ammo crates from the weighhouse or the guard camp.",
                "都没进水，能用。", "Still dry. Good.");
            Side(entries, 590307, 5, 16, "旧药箱", "The Old Medicine Chest",
                "把林场兽医室药柜里的旧药箱带回来。", "Bring back the old medicine chest from the forestry vet clinic.",
                "还是那把锁。", "Same old lock.");
            Side(entries, 590308, 5, 0, "老方子", "The Old Prescription",
                "在卫生所找回那本手写的方子。", "Find the handwritten prescriptions at the clinic.",
                "我老伴的字，我认得。", "I know my husband’s hand.");
            Side(entries, 590309, 6, 0, "没寄出的信", "Unsent Letters",
                "找齐三封老信，投进移民纪念碑旁的邮筒。", "Post three old letters in the box by the settlers’ memorial.",
                "迟了这么多年，总算投进去了。", "Years late, but finally posted.");
            Side(entries, 590310, 6, 0, "加急", "Express Delivery",
                "把包裹交给测月站宿舍楼里的老观测员。", "Deliver the parcel to the old observer in the dormitory.",
                "下回的邮资算我的。", "Your next one is on me.");
            Side(entries, 590311, 7, 0, "书接上回", "Where We Left Off",
                "去纪念品商店，找老板娘取回半本话本。", "Retrieve the half-finished storybook from the souvenir shopkeeper.",
                "我闺女还给我夹了张书签。", "My daughter even left me a bookmark.");
            Side(entries, 590312, 8, BossRushItemIds.MwSouvenirMagnet, "景区盖章本", "Stamp Book",
                "盖齐观景台、石拱桥、回转窑、了望塔和测月站正门五个章。", "Stamp the book at the overlook, stone bridge, rotary kiln, watchtower and observatory gate.",
                "集齐啦。夜游的这一枚送你。", "All five! Here’s a night tour magnet.");
            Side(entries, 590313, 9, 0, "讲解词", "Tour Notes",
                "到地下库房的文物修复间取回手写底稿。", "Recover the handwritten draft from the restoration room below the museum.",
                "……写得真好。可惜不是这么回事。", "...Beautifully written. A pity it never happened.");
            Side(entries, 590314, 10, 72, "对表", "Cross-check",
                "夜里去天线阵，读三块仪表的数。", "Read all three meters at the antenna array at night.",
                "……还是那个位置。", "...Still in the same spot.");
            Side(entries, 590315, 10, 0, "最后一页", "The Last Page",
                "下到地下观测室井底，带回观测台上最后一页记录。", "Bring back the last observation sheet from the bottom of the shaft.",
                "你留着吧。", "You keep it.");
            Side(entries, 590316, 11, 340, "保险丝", "Fuses",
                "去水泥厂机修间，找石伯拿一盒保险丝。", "Collect a box of fuses from Uncle Shi at the cement plant workshop.",
                "通上了。听。", "Power’s back. Listen.");
        }

        private static void Side(List<NpcQuestDef> entries, int id, int resident, int gift, string zh, string en,
            string taskZh, string taskEn, string endZh, string endEn)
        {
            int chain = NpcQuestCatalog.FirstMoonwatchChain + resident;
            int index = 0;
            foreach (var quest in entries) if (quest.Chain == chain) index++;
            entries.Add(new NpcQuestDef
            {
                Chain = chain, Index = index, QuestId = id, GiftTypeId = gift,
                NameZh = zh, NameEn = en, BodyZh = taskZh, BodyEn = taskEn,
                AcceptZh = taskZh, AcceptEn = taskEn, FinishZh = endZh, FinishEn = endEn,
                Money = index == 0 ? 1500 : 3000, Exp = index == 0 ? 800 : 1500,
                Facts = new[] { NpcQuestFact.MoonwatchSide + (id - Start) }, FactGoals = new[] { 1 }
            });
        }
    }
}
