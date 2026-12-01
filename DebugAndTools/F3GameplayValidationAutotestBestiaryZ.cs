#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryZ.cs - 百兽志全自动验收里 Z 收尾的用例（Dev 构建）
// ============================================================================
// 由 F3GameplayValidationAutotestBestiary.cs 的断言分派转进来（步骤 id BEST_AUTO_Z_，清单 M_BESTIARY_99；计划 13.9）：
//   出击（风暴区，紧跟 surge_flip 之后、surge_restore 之前）
//                  assert:z_news   岚潮刚翻转：翻转日记成今天的日报期号，日报头条选岚潮稿（BestiaryNews.SurgeFlippedOn，
//                                  DailyReportContent.BuildHeadline 的第一档）；叮当、羽织、阿稳、其他 NPC 各问 40 次见闻，
//                                  每人至少说一次、说的只有自己那一句岚潮见闻（不是地图 Boss 传闻）、四人四句各不相同。
// 只读：不写存档、不改日报、不刷怪；问见闻只消耗 UnityEngine.Random 的随机数。日报读不到期号（专用测试档还没出过第一期）时记 SKIP。
// 选稿顺序与两版稿的种子由夹具 ContentThirdReviewFixes（BestiaryHeadlines 7 条）离线核，这里只核游戏里的事实对得上。
// ============================================================================

using System.Collections.Generic;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        /// <summary>每位 NPC 问几次见闻（翻转当天每次 60% 说一句，40 次一次都不说的机会约 10^-16）。</summary>
        private const int BestiaryZNewsTries = 40;
        /// <summary>代表「其他 NPC」的 id：不是叮当、羽织、阿稳，拿到的应是通用那一句。</summary>
        private const string BestiaryZGenericNpc = "bestiary_autotest_npc";

        private static F3AutotestAssertion EvaluateBestiaryZAssert(string label, string[] args)
        {
            switch (Arg(args, 0))
            {
                case "z_news": return BestiaryZAssertNews(label);
                default: return AutotestAssertion(label, "FAIL", "assert_not_implemented", null);
            }
        }

        private static F3AutotestAssertion BestiaryZAssertNews(string label)
        {
            int today = BestiaryLedger.ReportDay();
            int flipDay = BestiaryLedger.SurgeFlipDay;
            bool flipped = StormSurgeState.FlippedNow;
            string metrics = "today=" + today + ",flip_day=" + flipDay + ",flipped=" + (flipped ? "1" : "0");
            if (today < 1) return AutotestAssertion(label, "SKIP", "report_day_unavailable", metrics);
            if (!flipped) return AutotestAssertion(label, "FAIL", "surge_not_flipped", metrics);
            if (flipDay != today) return AutotestAssertion(label, "FAIL", "flip_day_not_today", metrics);
            if (!BestiaryNews.SurgeFlippedOn(today)) return AutotestAssertion(label, "FAIL", "headline_not_surge", metrics);

            string[] npcs = { GoblinAffinityConfig.NPC_ID, NurseAffinityConfig.NPC_ID, BestiaryNews.CourierNpcId, BestiaryZGenericNpc };
            var lines = new HashSet<string>();
            string why = null;
            for (int n = 0; n < npcs.Length; n++)
            {
                string line = null;
                int said = 0;
                bool mixed = false;
                for (int i = 0; i < BestiaryZNewsTries; i++)
                {
                    string got = BestiaryNews.TryNpcLine(npcs[n]);
                    if (got == null) continue;
                    said++;
                    if (line == null) line = got;
                    else if (got != line) mixed = true;
                }
                metrics += "," + npcs[n] + "=" + said + "/" + BestiaryZNewsTries;
                if (why == null && said == 0) why = "npc_never_told:" + npcs[n];
                if (why == null && mixed) why = "npc_line_not_surge:" + npcs[n];
                if (line != null) lines.Add(line);
            }
            if (why == null && lines.Count != npcs.Length) why = "npc_lines_not_distinct:" + lines.Count;
            return AutotestBool(label, why == null, why, metrics);
        }
    }
}
#endif
