// ============================================================================
// BestiaryNews.cs - 百兽志给日报头条和 NPC 闲聊的见闻（Z 包；计划 6.1「演出」、6.11、第 7 节「日报」）
// ============================================================================
// 只读：当天小计读 BestiaryLedger.Data，世界阶段读 StormSurgeState.FlippedNow（存档值，不跟开图快照），翻转日读
//   BestiaryLedger.SurgeFlipDay；不写任何存档，也不改日报存档。
// 天数口径：翻转日与巢穴主 / 稀有小计都按日报期号记（BestiaryLedger.ReportDay），日报读「昨天」与它的期号同一天。
// 日报头条：DailyReportContent.BuildHeadline 调 SurgeFlippedOn / YesterdayTally 选稿；稿子在那边写，这里只给事实。
// NPC 闲聊：NPCDialogueSystem.GetDialogue（叮当、羽织、常驻鸭子 NPC 的问候 / 闲聊）和阿稳的随机气泡各问一次 TryNpcLine。
//   翻转当天与次日：各人说一句岚潮见闻；之后：偶尔说一句地图上那几只 Boss 的传闻。只说见闻，不讲机制、不报数字。
// 每次都是现读现算，没有缓存，也没有订阅。全程 no-throw。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal static class BestiaryNews
    {
        /// <summary>阿稳没有好感配置，问见闻时用这个 id。</summary>
        internal const string CourierNpcId = "courier_awen";

        /// <summary>翻转当天与次日，每次问候说岚潮见闻的机会。</summary>
        private const float SurgeLineChance = 0.6f;

        /// <summary>之后每次问候说一句地图 Boss 传闻的机会。</summary>
        private const float RumorLineChance = 0.25f;

        #region 日报

        /// <summary>岚潮是不是在这一期（日报期号）翻转的。</summary>
        internal static bool SurgeFlippedOn(int reportDay)
        {
            try { return reportDay >= 1 && StormSurgeState.FlippedNow && BestiaryLedger.SurgeFlipDay == reportDay; }
            catch (Exception) { return false; }
        }

        /// <summary>日报第 today 期读「昨天」的巢穴主 / 稀有击杀小计（只算主角亲手打倒的）。</summary>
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
                if (!StormSurgeState.FlippedNow) return null;

                int today = BestiaryLedger.ReportDay();
                int flipDay = BestiaryLedger.SurgeFlipDay;
                bool freshSurge = today >= 1 && flipDay >= 1 && today >= flipDay && today - flipDay <= 1;
                if (freshSurge)
                {
                    return UnityEngine.Random.value < SurgeLineChance ? SurgeLine(npcId) : null;
                }
                return UnityEngine.Random.value < RumorLineChance ? RumorLine() : null;
            }
            catch (Exception) { return null; }
        }

        private static string SurgeLine(string npcId)
        {
            if (npcId == GoblinAffinityConfig.NPC_ID)
            {
                return L10n.T("外头的雷打了一宿，我货架上的瓶瓶罐罐跟着抖。",
                    "Thunder rolled all night out there. Every jar on my shelf was rattling.");
            }
            if (npcId == NurseAffinityConfig.NPC_ID)
            {
                return L10n.T("今天送来的伤员身上都有股焦味。外面的云，颜色不对。",
                    "Everyone brought in today smells scorched. The clouds out there are the wrong color.");
            }
            if (npcId == CourierNpcId)
            {
                return L10n.T("风暴区那边的云漫过来了，我送件绕了三条路。",
                    "The Storm Zone clouds are spreading. I had to take three detours on my route.");
            }
            return L10n.T("天边那团云，一天比一天近。",
                "That cloud on the horizon gets closer every day.");
        }

        /// <summary>地图上那几只 Boss 的传闻（计划 6.11）：龙皇的那句要先在地图里打倒过龙裔才说。</summary>
        private static string RumorLine()
        {
            bool dragonKing = false;
            try
            {
                BestiarySaveData d = BestiaryLedger.Data;
                dragonKing = d != null && d.DescendantSlainInMap;
            }
            catch (Exception) { dragonKing = false; }

            int pick = UnityEngine.Random.Range(0, dragonKing ? 3 : 2);
            if (pick == 0)
            {
                return L10n.T("零号区洞口外头老有火光，草皮都烧黑了一片。",
                    "There's always firelight outside the Ground Zero cave. The grass there is scorched black.");
            }
            if (pick == 1)
            {
                return L10n.T("农场镇那片麦田，半夜别去。我听见里头有人唱歌，不像人唱的。",
                    "Stay out of the Farm Town wheat at night. Someone was singing in there, and it didn't sound human.");
            }
            return L10n.T("风暴区的云里有东西在吼，比雷还响。",
                "Something in the Storm Zone clouds roars louder than the thunder.");
        }

        #endregion
    }
}
