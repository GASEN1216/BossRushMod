// ============================================================================
// PetNestUIMuseumPage.cs - 图鉴页的数据组装
// ============================================================================
// 与 PetNestUIPages.cs 是同一个 partial 类，拆开为行数预算：
//   - 图鉴铺满全谱系：没遇到的血脉也占一格（剪影 + 「？？？」）；点进去看元素、家里有几只、遗魂进度、怎么解锁；
//   - 驯养成就一行一个；
//   - 老存档里走丢的崽（以前外出会回不来）排在最上面，一颗按钮全部接回家。
// 本文件同样**不创建 canvas、不碰 sortingOrder**，只组装只读数据。
// ============================================================================

using System;
using System.Collections.Generic;

namespace BossRush
{
    internal static partial class PetNestUIPages
    {
        #region 图鉴

        /// <summary>驯养成就 id（注册在 BossRushAchievementManager「驯养成就」一节，顺序即展示顺序）。</summary>
        private static readonly string[] TamingAchievementIds =
        {
            "petnest_first_hatch", "petnest_lineage_10", "petnest_lineage_30", "petnest_shiny", "petnest_memorial",
        };

        /// <summary>图鉴页：血脉网格（全谱系）+ 驯养成就；有走丢的崽时底部给「接它们回家」。</summary>
        internal static PetNestPageContent BuildMuseumPage(Action<string> openLineage, Action bringHome)
        {
            PetNestPageContent page = new PetNestPageContent();
            page.Title = T("Page_Museum");

            PetNestMuseumData museum = PetNestPersistenceAccess.Museum;
            Dictionary<string, PetNestLineageStats> byKey = new Dictionary<string, PetNestLineageStats>(StringComparer.Ordinal);
            for (int i = 0; i < museum.lineages.Count; i++)
            {
                PetNestLineageStats stats = museum.lineages[i];
                if (stats != null && !string.IsNullOrEmpty(stats.lineageKey)) byKey[stats.lineageKey] = stats;
            }

            int unlocked = 0;
            int seen = 0;
            IList<PetNestLineageInfo> lineages = PetNestLineageCatalog.All;
            for (int i = 0; i < lineages.Count; i++)
            {
                PetNestLineageInfo lineage = lineages[i];
                if (lineage == null) continue;
                PetNestLineageStats stats;
                byKey.TryGetValue(lineage.LineageKey, out stats);
                if (stats != null)
                {
                    seen++;
                    if (stats.unlocked) unlocked++;
                }
                page.Cards.Add(BuildLineageCard(lineage, stats, openLineage));
            }

            // 百兽有八十多种，孵过的才上页，不拿一墙问号占地方。
            int beasts = 0;
            foreach (PetNestLineageStats stats in museum.lineages)
            {
                PetNestLineageInfo beast;
                if (stats == null || !stats.unlocked || !PetNestLineageCatalog.TryGet(stats.lineageKey, out beast) || !beast.IsBeast) continue;
                beasts++;
                page.Cards.Add(BuildLineageCard(beast, stats, openLineage));
            }

            // 扩建按「孵过的血脉」算，Boss 与百兽都算：抬头分开写，免得以为只算 Boss（2026-12-09）
            page.Body = L10n.T("Boss 孵过 ", "Bosses hatched ") + unlocked + " / " + lineages.Count
                + L10n.T(" · 遇到过 ", " · Met ") + seen
                + (beasts > 0 ? L10n.T(" · 百兽 ", " · Beasts ") + beasts : string.Empty);
            string milestone = DescribeCapacityMilestone();
            if (milestone != null) page.Body += " · " + milestone;

            string homes = PetNestAdoption.DescribeHomes();
            if (homes != null) page.Body += "\n" + homes;

            AppendTamingAchievements(page);
            int lost = PetNestLostCubs.Count;
            if (lost > 0 && bringHome != null)
            {
                page.Body += L10n.T("\n有 " + lost + " 只走丢的崽找到了", "\n" + lost + (lost == 1 ? " lost hatchling has been found" : " lost hatchlings have been found"));
                page.Actions.Add(new PetNestActionData
                {
                    Label = L10n.T("接它们回家", "Bring them home"),
                    IsPrimary = true,
                    OnClick = bringHome,
                });
            }
            return page;
        }

        private static PetNestCardData BuildLineageCard(PetNestLineageInfo lineage, PetNestLineageStats stats, Action<string> openLineage)
        {
            // 网格格子：Title = 名字，Subtitle = 第一行数字（击杀 · 孵化），Body = 第二行（元素 · 最高等级 · 外出 · 异色）。
            // card.Shiny 只给格子描一圈金边，**不挂流光**：标题是白字血脉名，流光挂上去看不出（2026-09-23 复核第 12 项）。
            PetNestCardData card = new PetNestCardData();
            card.Key = lineage.LineageKey;
            card.Icon = ResolveLineagePortrait(lineage.LineageKey);
            if (stats == null)
            {
                // 没遇到过：剪影 + 问号，不剧透名字（图鉴口径）；没有可看的详情，不可点
                card.Title = L10n.T("？？？", "???");
                card.IconLocked = true;
                card.Subtitle = L10n.T("未遇到", "Not encountered");
                card.Body = L10n.T("打倒它就会登记", "Defeat it to log it");
                return card;
            }

            card.Title = lineage.DisplayName;
            card.Shiny = stats.shinyHatched > 0;
            card.IconLocked = !stats.unlocked;
            string key = lineage.LineageKey;
            card.OnCardClick = delegate { openLineage(key); };
            if (!stats.unlocked)
            {
                card.Subtitle = L10n.T("未解锁", "Locked") + " · " + L10n.T("击杀", "Kills") + " " + stats.kills;
                card.Body = L10n.T("孵化一只就解锁", "Hatch one to unlock");
                return card;
            }
            card.Subtitle = L10n.T("击杀", "Kills") + " " + stats.kills
                + " · " + L10n.T("孵化", "Hatched") + " " + stats.hatched;
            card.Body = DescribeElement(lineage.Element)
                + " · " + L10n.T("最高 Lv", "Best Lv") + stats.maxLevel
                + " · " + L10n.T("外出", "Trips") + " " + stats.expeditions
                + (stats.shinyHatched > 0
                    ? " · <color=" + PetNestChroma.ShinyTextHex + ">★" + stats.shinyHatched + "</color>"
                    : string.Empty);
            return card;
        }

        /// <summary>
        /// 血脉详情（图鉴浮层卡）：元素、家里几只、遗魂进度、战绩；未解锁的写怎么解锁。画法在 PetNestUIMuseumDetail.cs。
        /// </summary>
        internal static PetNestDetailData BuildLineageDetail(string lineageKey)
        {
            PetNestDetailData detail = new PetNestDetailData();
            PetNestLineageInfo lineage;
            if (!PetNestLineageCatalog.TryGet(lineageKey, out lineage) || lineage == null)
            {
                detail.Title = L10n.T("找不到这条血脉", "Bloodline not found");
                return detail;
            }
            PetNestLineageStats stats = null;
            List<PetNestLineageStats> all = PetNestPersistenceAccess.Museum.lineages;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] != null && string.Equals(all[i].lineageKey, lineageKey, StringComparison.Ordinal)) stats = all[i];
            }
            bool unlocked = stats != null && stats.unlocked;

            detail.Icon = ResolveLineagePortrait(lineageKey);
            detail.Title = lineage.DisplayName;
            detail.Shiny = stats != null && stats.shinyHatched > 0;
            detail.Subtitle = DescribeElement(lineage.Element) + L10n.T(" 系", "")
                + " · " + (unlocked ? L10n.T("已解锁", "Unlocked") : L10n.T("未解锁", "Locked"));

            if (!unlocked)
            {
                detail.Sections.Add(new KeyValuePair<string, string>(L10n.T("怎么解锁", "How to unlock"),
                    L10n.T("孵化一只这条血脉的崽。打倒它有机会掉遗种蛋，每次击杀都会攒下它的遗魂，攒够 "
                            + PetNestTuning.SoulsPerCondensedEgg + " 就能在孵化页凝一枚。",
                        "Hatch one of this bloodline. Defeating it may drop a relic egg, and every kill banks its souls; "
                            + PetNestTuning.SoulsPerCondensedEgg + " condense an egg on the Hatch tab.")));
            }

            int souls = PetNestService.GetSouls(lineageKey);
            detail.Sections.Add(new KeyValuePair<string, string>(T("SoulLedger"),
                souls + " / " + PetNestTuning.SoulsPerCondensedEgg
                + (souls >= PetNestTuning.SoulsPerCondensedEgg
                    ? L10n.T("，够凝一枚蛋了", ", enough for an egg")
                    : L10n.T("，还差 " + (PetNestTuning.SoulsPerCondensedEgg - souls), ", " + (PetNestTuning.SoulsPerCondensedEgg - souls) + " to go"))));

            int inNest = 0;
            string names = string.Empty;
            List<PetNestPetRecord> pets = PetNestService.Pets;
            for (int i = 0; i < pets.Count; i++)
            {
                PetNestPetRecord pet = pets[i];
                if (pet == null || !string.Equals(pet.lineageKey, lineageKey, StringComparison.Ordinal)) continue;
                inNest++;
                if (inNest <= 4) names += (names.Length > 0 ? L10n.T("、", ", ") : string.Empty) + PetNestService.GetDecoratedPetName(pet);
            }
            detail.Sections.Add(new KeyValuePair<string, string>(L10n.T("家里", "At home"),
                inNest == 0
                    ? L10n.T("一只都没有", "None")
                    : inNest + L10n.T(" 只：", ": ") + names + (inNest > 4 ? L10n.T(" 等", " and more") : string.Empty)));

            if (stats != null)
            {
                detail.Sections.Add(new KeyValuePair<string, string>(L10n.T("记录", "Record"),
                    L10n.T("击杀 ", "Kills ") + stats.kills
                    + L10n.T(" · 孵化 ", " · Hatched ") + stats.hatched
                    + L10n.T(" · 异色 ", " · Shiny ") + stats.shinyHatched
                    + L10n.T(" · 最高 Lv", " · Best Lv") + stats.maxLevel
                    + L10n.T(" · 外出 ", " · Trips ") + stats.expeditions));
            }
            return detail;
        }

        /// <summary>驯养成就（E-3）：一行一个，已达成写「已达成」，没达成写条件；隐藏成就达成前只写「？？？」。</summary>
        private static void AppendTamingAchievements(PetNestPageContent page)
        {
            PetNestSection section = new PetNestSection();
            int done = 0;
            for (int i = 0; i < TamingAchievementIds.Length; i++)
            {
                BossRushAchievementDef def;
                bool unlocked;
                try
                {
                    def = BossRushAchievementManager.GetAchievement(TamingAchievementIds[i]);
                    unlocked = BossRushAchievementManager.IsUnlocked(TamingAchievementIds[i]);
                }
                catch (Exception)
                {
                    continue;
                }
                if (def == null) continue;
                if (unlocked) done++;
                bool chinese = L10n.IsChinese;
                PetNestCardData row = new PetNestCardData();
                row.Key = def.id;
                row.Title = unlocked || !def.isHidden ? (chinese ? def.nameCN : def.nameEN) : L10n.T("？？？", "???");
                row.Subtitle = unlocked ? L10n.T("已达成", "Unlocked") : L10n.T("未达成", "Locked");
                row.Body = unlocked || !def.isHidden ? (chinese ? def.descCN : def.descEN) : L10n.T("达成后揭晓", "Revealed when unlocked");
                // 已达成的格子描金边（与异色同一个稀有口径），未达成的保持素色
                row.Shiny = unlocked;
                section.Items.Add(row);
            }
            if (section.Items.Count == 0) return;
            section.Title = L10n.T("驯养成就 ", "Taming achievements ") + done + " / " + section.Items.Count;
            page.Sections.Add(section);
        }

        #endregion
    }
}
