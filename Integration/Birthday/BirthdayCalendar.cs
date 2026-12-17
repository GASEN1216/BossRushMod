// ============================================================================
// BirthdayCalendar.cs - 12 月生日活动的日子、存档键与每年礼包内容（唯一来源）
// ============================================================================
// 2026-12-09 owner 问答定稿：
//   - 礼包：整个 12 月第一次回基地送一份，每个存档每年一份（键带年份）；
//     礼包 = 生日蛋糕 + 当年小猪鲨的新研究 + 当年的年礼手稿（年礼进收藏册，不算集齐、不进掉落）。
//     某年在 TryGetYearGift 里没登记时只送蛋糕。
//   - 活动周：12-16 起 7 天。许愿台换寿灯、写的话前面加【生日】标记（飞书表不改）；
//     NPC 偶尔说一句见闻（不点破是谁的生日）；伙伴叼回一块蛋糕（每个存档每年一次）。
//   - 时间一律取本机时间：玩家在哪个时区，就按哪个时区的 12-16 过。
// ============================================================================

using System;

namespace BossRush
{
    internal static class BirthdayCalendar
    {
        internal const int Month = 12;
        internal const int Day = 16;
        /// <summary>活动周天数：从 12-16 零点起算。</summary>
        internal const int FestivalDays = 7;

        /// <summary>活动周里许愿台送出的话加在最前面，写进飞书「心愿内容」；星灯上墙前去掉。</summary>
        internal const string BlessingTag = "【生日】";

#if BOSSRUSH_DEV
        /// <summary>F3：把今天当成活动周里（只改内存，不写存档）。</summary>
        internal static bool DevForceFestival;
#endif

        private static bool DevForced
        {
            get
            {
#if BOSSRUSH_DEV
                return DevForceFestival;
#else
                return false;
#endif
            }
        }

        /// <summary>今天是否在 12-16 起的活动周里。</summary>
        internal static bool IsFestival(DateTime now)
        {
            if (now.Month != Month) return false;
            DateTime start = new DateTime(now.Year, Month, Day);
            return now >= start && now < start.AddDays(FestivalDays);
        }

        internal static bool FestivalNow { get { return DevForced || IsFestival(DateTime.Now); } }

        /// <summary>礼包季：整个 12 月。</summary>
        internal static bool GiftSeasonNow { get { return DevForced || DateTime.Now.Month == Month; } }

        internal static int CurrentYear { get { return DateTime.Now.Year; } }

        /// <summary>每个存档每年一份礼包。旧版的「BossRush_BirthdayCakeGiven_2024」只送过一次蛋糕，不再读写。</summary>
        internal static string GiftKey(int year) { return "BossRush_BirthdayGift_" + year; }

        /// <summary>今年的礼包已经送出几件（按礼包顺序）。中途报错时下次从这里接着送，送过的不再重发（SCHEMA+，旧档缺键为 0）。</summary>
        internal static string GiftProgressKey(int year) { return "BossRush_BirthdayGiftSent_" + year; }

        /// <summary>伙伴叼蛋糕：每个存档每年一次。</summary>
        internal static string PetCakeKey(int year) { return "BossRush_BirthdayPetCake_" + year; }

        /// <summary>活动周里、今年还没有伙伴叼过蛋糕（读档失败按「叼过了」处理，宁可不给）。</summary>
        internal static bool PetCakeDue
        {
            get
            {
                if (!FestivalNow) return false;
                try
                {
                    string key = PetCakeKey(CurrentYear);
                    return !(Saves.SavesSystem.KeyExisits(key) && Saves.SavesSystem.Load<bool>(key));
                }
                catch (Exception) { return false; }
            }
        }

        /// <summary>蛋糕放到地上之后记一笔：今年这个存档不再叼。</summary>
        internal static void MarkPetCakeGiven()
        {
            try { Saves.SavesSystem.Save<bool>(PetCakeKey(CurrentYear), true); }
            catch (Exception e) { ModBehaviour.DevLog("[Birthday] 记录伙伴叼蛋糕失败: " + e.Message); }
        }

        /// <summary>
        /// 某年的礼包附带什么：小猪鲨当年的新研究（几件）与当年的年礼手稿。没登记的年份只送蛋糕。
        /// 往后每年在这里加一行，手稿进 CollectibleCatalog 的年礼系列。
        /// </summary>
        internal static bool TryGetYearGift(int year, out int researchTypeId, out int researchCount, out int keepsakeTypeId)
        {
            switch (year)
            {
                case 2026:
                    researchTypeId = BossRushItemIds.RandomTeleportPotion;
                    researchCount = 3;
                    keepsakeTypeId = BossRushItemIds.KeepsakeResearchNotes2026;
                    return true;
                default:
                    researchTypeId = 0;
                    researchCount = 0;
                    keepsakeTypeId = 0;
                    return false;
            }
        }

        /// <summary>礼包送到时蛋糕祝福之后的第二行：说说今年包裹里多了什么。没登记的年份返回 null。</summary>
        internal static string ParcelLine(int year)
        {
            switch (year)
            {
                case 2026:
                    return L10n.T("包裹里还有 3 瓶随机传送药剂和几页手稿，是小猪鲨今年的新研究。",
                        "The parcel also holds 3 Random Teleport Potions and a few pages of notes: Little Pig Shark's research this year.");
                default:
                    return null;
            }
        }

        /// <summary>去掉开头的【生日】标记；有标记返回 true。</summary>
        internal static bool TryStripBlessingTag(string text, out string stripped)
        {
            stripped = text;
            if (string.IsNullOrEmpty(text)) return false;
            string trimmed = text.TrimStart();
            if (!trimmed.StartsWith(BlessingTag, StringComparison.Ordinal)) return false;
            stripped = trimmed.Substring(BlessingTag.Length).TrimStart();
            return true;
        }
    }
}
