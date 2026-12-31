// ============================================================================
// PetNestUIPages.cs - 遗种巢面板页的数据组装
// ============================================================================
// 单向数据流：服务层状态 -> 这里组装成只读快照 -> PetNestUI 只负责画。
// 页面本身不写存档；按钮回调只调服务层入口并返回 failureReasonId。
// 本文件**不创建 canvas、不碰 sortingOrder**。伙伴页的文案在 PetNestUINestPage.cs，图鉴在 PetNestUIMuseumPage.cs。
// ============================================================================

using System;
using System.Collections.Generic;

namespace BossRush
{
    /// <summary>一个页面的只读内容快照。</summary>
    internal sealed class PetNestPageContent
    {
        /// <summary>页面标题（已本地化）。</summary>
        public string Title;
        /// <summary>正文 / 摘要（已本地化）。</summary>
        public string Body;
        /// <summary>网格卡片（能孵的蛋与遗魂、血脉图鉴）。</summary>
        public List<PetNestCardData> Cards = new List<PetNestCardData>();
        /// <summary>网格下面的分区（驯养成就）。</summary>
        public List<PetNestSection> Sections = new List<PetNestSection>();
        /// <summary>底部动作按钮（全部孵化、接它们回家）。</summary>
        public List<PetNestActionData> Actions = new List<PetNestActionData>();
    }

    /// <summary>一个分区：区头 + 若干格。</summary>
    internal sealed class PetNestSection
    {
        public string Title;
        public List<PetNestCardData> Items = new List<PetNestCardData>();
    }

    /// <summary>一格的只读数据。</summary>
    internal sealed class PetNestCardData
    {
        /// <summary>标题（血脉名 / 成就名）。</summary>
        public string Title;
        /// <summary>副标题。</summary>
        public string Subtitle;
        /// <summary>正文（产出、统计）。</summary>
        public string Body;
        /// <summary>是否异色（用 Legendary token 高亮）。</summary>
        public bool Shiny;
        /// <summary>点这一格的回调；null 表示不可点。</summary>
        public Action OnCardClick;
        /// <summary>图（Boss 立绘 / 官方图标 / 物品图标）。取不到为 null，**不画那一格**（UA-10）。</summary>
        public UnityEngine.Sprite Icon;
        /// <summary>图压成剪影（未解锁的血脉）。</summary>
        public bool IconLocked;
        /// <summary>进度条 0–1；小于 0 表示不画（保底、遗魂账本）。</summary>
        public float Progress = -1f;
        /// <summary>进度条下面的数字（「12 / 20 遗魂」）。</summary>
        public string ProgressText;
        /// <summary>稳定身份（血脉 key / 成就 id）。同页重绘时据此让进度条从旧值走到新值。</summary>
        public string Key;
    }

    /// <summary>图鉴里一条血脉的详情。</summary>
    internal sealed class PetNestDetailData
    {
        public UnityEngine.Sprite Icon;
        public string Title;
        public bool Shiny;
        public string Subtitle;
        /// <summary>分区：区头 + 正文。</summary>
        public List<KeyValuePair<string, string>> Sections = new List<KeyValuePair<string, string>>();
    }

    /// <summary>底部动作条上的一颗按钮；可点才建。</summary>
    internal sealed class PetNestActionData
    {
        /// <summary>按钮文案（已本地化）。</summary>
        public string Label;
        /// <summary>点击回调。</summary>
        public Action OnClick;
        /// <summary>这一屏的主操作（AccentFill 整块填充，每屏最多一个，§4.14）。</summary>
        public bool IsPrimary;
    }

    /// <summary>伙伴盒子的排序。</summary>
    internal enum PetNestSortMode
    {
        /// <summary>入巢顺序（存档里的原序）。</summary>
        Arrival = 0,
        /// <summary>等级从高到低。</summary>
        Level = 1,
        /// <summary>按血脉名聚在一起。</summary>
        Lineage = 2,
        /// <summary>异色、炫彩、收藏在前。</summary>
        Rarity = 3,
    }

    /// <summary>各页的内容组装器。无状态，每次打开重新组装。</summary>
    internal static partial class PetNestUIPages
    {
        /// <summary>
        /// 最近一次操作的失败提示（已本地化）。面板每次重绘时读它并显示在顶部。
        /// 不给反馈的话，巢满 / 存档写屏障这些失败在界面上与"点歪了"
        /// 完全无法区分——玩家只会反复点同一个按钮。
        ///
        /// **进程级静态**，因此必须在面板关闭时显式清掉：不清会把上一次
        /// （甚至上一个存档槽）的失败提示带到下次开面板时重新弹一遍。
        /// </summary>
        internal static string LastFailureText;

        /// <summary>清空跨面板残留的失败提示。面板关闭 / 过图 / 切档都要调。</summary>
        internal static void ClearLastFailureText()
        {
            LastFailureText = null;
        }

        /// <summary>把 out failureReasonId 转成玩家可读文案并记下来。</summary>
        private static void NoteFailure(bool ok, string failureReasonId)
        {
            LastFailureText = ok || string.IsNullOrEmpty(failureReasonId)
                ? null
                : PetNestLocalization.DescribeFailure(failureReasonId);
        }

        /// <summary>供同层弹窗（如命名弹窗）回写失败原因。</summary>
        internal static void NoteExternalFailure(bool ok, string failureReasonId)
        {
            NoteFailure(ok, failureReasonId);
        }

        /// <summary>清空失败提示（切页时调）。</summary>
        internal static void ClearFailure()
        {
            LastFailureText = null;
        }

        private static string T(string suffix)
        {
            return LocalizationHelper.GetLocalizedText(PetNestTuning.LocalizationPrefix + suffix);
        }

        #region 图

        /// <summary>
        /// 血脉的图：图鉴立绘 → 官方角色图标 → null（审美审查 UA-10）。lineageKey 就是官方 preset nameKey，
        /// 与图鉴的 bossKey 同一套键。只借用 CodexPortraitCache，不卸载它（图鉴模块在 Mod 卸载时统一卸包）。
        /// 取不到返回 null，调用方**不画那一格**，不退回汉字或灰方块。
        /// </summary>
        internal static UnityEngine.Sprite ResolveLineagePortrait(string lineageKey)
        {
            if (string.IsNullOrEmpty(lineageKey)) return null;
            try
            {
                BestiaryFamily beast = PetNestBeasts.FamilyOf(lineageKey);
                if (beast != null) return CodexPortraitCache.GetBestiaryPortrait(beast.Id, false);
                UnityEngine.Sprite portrait = CodexPortraitCache.GetPortrait(lineageKey);
                return portrait != null ? portrait : CodexPortraitCache.GetOfficialIcon(lineageKey);
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>物品图标（官方物品表元数据 → 预制体）。取不到返回 null。</summary>
        internal static UnityEngine.Sprite ResolveItemIcon(int typeId)
        {
            try
            {
                ItemStatsSystem.ItemMetaData meta = ItemStatsSystem.ItemAssetsCollection.GetMetaData(typeId);
                if (meta.id == typeId && meta.icon != null) return meta.icon;
                ItemStatsSystem.Item prefab = ItemStatsSystem.ItemAssetsCollection.GetPrefab(typeId);
                return prefab != null ? prefab.Icon : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string LineageName(string lineageKey)
        {
            PetNestLineageInfo lineage;
            return PetNestLineageCatalog.TryGet(lineageKey, out lineage) && lineage != null
                ? lineage.DisplayName
                : lineageKey;
        }

        #endregion

        #region 页签徽标

        /// <summary>
        /// 页签上的小数字：伙伴 = 刚回家、还没看收获的，孵化 = 能孵的蛋 + 够数的遗魂，图鉴 = 能接回家的崽。
        /// 没有要做的事时返回 null，页签只写名字。只在重绘时跑，不是热路径。
        /// </summary>
        internal static string DescribeTabBadge(PetNestUIPage page)
        {
            try
            {
                int count = 0;
                if (page == PetNestUIPage.Hatch)
                {
                    if (PetNestService.IsFull) return null;
                    count = CountKnownEggs(PetNestHatchService.CollectAvailableEggs()) + PetNestHatchService.CountCondensable();
                }
                else if (page == PetNestUIPage.Nest)
                {
                    count = PetNestExpeditionService.GetPendingReveals().Count;
                }
                else
                {
                    count = PetNestLostCubs.Count;
                }
                return count > 0 ? " ·" + count : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        #endregion

        #region 共用文案

        /// <summary>扩建提示：「解锁更多血脉可以扩建巢（3 / 5）」；已到上限返回 null。容量数字取自 Tuning，避免两套真相。</summary>
        internal static string DescribeCapacityMilestone()
        {
            int[] milestones = PetNestTuning.NestCapacityMilestoneLineageCounts;
            if (milestones == null || milestones.Length == 0
                || PetNestService.Capacity >= PetNestTuning.MaxNestCapacity) return null;
            int unlocked = PetNestMuseumStats.UnlockedLineageCount;
            int next = milestones[milestones.Length - 1];
            for (int i = 0; i < milestones.Length; i++)
            {
                if (unlocked < milestones[i]) { next = milestones[i]; break; }
            }
            return T("CapacityMilestoneHint") + " (" + unlocked + " / " + next + ")";
        }

        #endregion

        #region 孵化

        /// <summary>孵化页：一格一种血脉。有蛋的点一下就孵，遗魂攒够的点一下凝蛋孵化，没攒够的画进度。</summary>
        internal static PetNestPageContent BuildHatchPage(Action refresh, Action<PetNestHatchResult> onHatched,
            Action<List<PetNestHatchResult>> onHatchedBatch = null)
        {
            PetNestPageContent page = new PetNestPageContent();
            page.Title = T("Page_Hatch");
            page.Body = DescribePity();

            // 巢满时格子不可点（审查 C-1，§4.14「能不能挂」与「点了会不会被拒」同一份判据）
            bool nestFull = PetNestService.IsFull;
            if (nestFull) page.Body += "\n" + DescribeNestFullHint();
            List<ItemStatsSystem.Item> eggs = PetNestHatchService.CollectAvailableEggs();
            int hatchable = AppendEggCards(page, eggs, refresh, onHatched, nestFull);
            // 单枚也有明确的主按钮。先从蛋卡取回调，不能误选随后追加的遗魂凝蛋卡。
            PetNestCardData firstEgg = page.Cards.Find(card => card.OnCardClick != null);
            AppendCondenseCards(page, refresh, onHatched, nestFull);
            if (page.Cards.Count == 0)
            {
                page.Body += "\n" + L10n.T("手边没有蛋。打倒 Boss 会掉遗种蛋，也会留下遗魂，攒够了能凝一枚。",
                    "No eggs yet. Bosses drop relic eggs and leave souls behind; enough souls make an egg.");
            }

            // 全部孵化（审查 C-2，抽卡十连口径）：两枚以上能孵时给一个页面级主操作，一次揭晓再看汇总。
            // 数量受巢的空位限制，按钮上写实际会孵几枚。
            int free = PetNestService.Capacity - PetNestService.PetCount;
            int batch = Math.Min(hatchable, free);
            if (batch == 1 && firstEgg != null)
            {
                page.Actions.Add(new PetNestActionData
                {
                    Label = L10n.T("孵化 · ", "Hatch · ") + firstEgg.Title,
                    IsPrimary = true,
                    OnClick = firstEgg.OnCardClick,
                });
            }
            else if (!nestFull && batch >= 2 && onHatchedBatch != null)
            {
                List<ItemStatsSystem.Item> captured = eggs;
                page.Actions.Add(new PetNestActionData
                {
                    Label = L10n.T("全部孵化（" + batch + " 枚）", "Hatch all (" + batch + ")"),
                    IsPrimary = true,
                    OnClick = delegate
                    {
                        string reason;
                        List<PetNestHatchResult> results = PetNestHatchService.TryHatchAll(captured, out reason);
                        // 孵出一部分后停下的原因也要让玩家看见（巢满是按钮数量算好的正常收尾，不提示）
                        NoteFailure(reason == null || (results.Count > 0 && reason == "nest_full"), reason);
                        if (results.Count > 0 && LastFailureText != null)
                        {
                            LastFailureText = L10n.T("孵出 " + results.Count + " 枚，其余没孵：", "Hatched " + results.Count + "; the rest didn't: ")
                                + LastFailureText;
                        }
                        if (results.Count > 0) onHatchedBatch(results);
                        if (refresh != null) refresh();
                    },
                });
            }

            return page;
        }

        /// <summary>能识别血脉的蛋有几枚（认不出的蛋原样留着，不算进「全部孵化」；Boss 池里关掉的 Boss 的蛋照样能孵）。</summary>
        private static int CountKnownEggs(List<ItemStatsSystem.Item> eggs)
        {
            int count = 0;
            for (int i = 0; i < eggs.Count; i++)
            {
                string key;
                PetNestLineageInfo lineage;
                if (PetNestHatchService.TryResolveEgg(eggs[i], out key, out lineage)) count++;
            }
            return count;
        }

        /// <summary>巢满时的下一步：送走几只腾位，或解锁更多血脉扩建。</summary>
        private static string DescribeNestFullHint()
        {
            return L10n.T("巢满了（" + PetNestService.PetCount + " / " + PetNestService.Capacity
                    + "）。送走几只，或者多孵几种血脉（Boss 与百兽都算），窝会变大。",
                "The nest is full (" + PetNestService.PetCount + " / " + PetNestService.Capacity
                    + "). Send a few away, or hatch more bloodlines (bosses and beasts both count) to grow it.");
        }

        /// <summary>保底：还差几枚必出（owner 2026-09-22 要保底，开蛋前就看得见）。</summary>
        private static string DescribePity()
        {
            PetNestNestData nest = PetNestService.Nest;
            string chroma = Gold(PetNestPity.RemainingUntilGuaranteed(nest.hatchesSinceChroma, PetNestTuning.ChromaPityHatches).ToString());
            string shiny = Gold(PetNestPity.RemainingUntilGuaranteed(nest.hatchesSinceShiny, PetNestTuning.ShinyPityHatches).ToString());
            return L10n.T("再孵 " + chroma + " 枚必出炫彩  ·  再孵 " + shiny + " 枚必出异色",
                "Chroma guaranteed within " + chroma + " hatches  ·  Shiny within " + shiny);
        }

        private static string Gold(string text)
        {
            return "<b><color=#" + UnityEngine.ColorUtility.ToHtmlStringRGB(BossRushUIColors.Accent) + ">" + text + "</color></b>";
        }

        /// <summary>同血脉的蛋合成一格「×N」；认不出血脉的蛋原样留着，不可点。</summary>
        private static int AppendEggCards(PetNestPageContent page, List<ItemStatsSystem.Item> eggs,
            Action refresh, Action<PetNestHatchResult> onHatched, bool nestFull)
        {
            int hatchable = 0;
            Dictionary<string, PetNestCardData> cards = new Dictionary<string, PetNestCardData>(StringComparer.Ordinal);
            Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < eggs.Count; i++)
            {
                ItemStatsSystem.Item egg = eggs[i];
                string key;
                PetNestLineageInfo lineage;
                bool known = PetNestHatchService.TryResolveEgg(egg, out key, out lineage);
                if (known) hatchable++;
                if (key == null) key = string.Empty;
                int count;
                counts.TryGetValue(key, out count);
                counts[key] = ++count;
                PetNestCardData card;
                if (!cards.TryGetValue(key, out card))
                {
                    card = new PetNestCardData();
                    card.Key = "egg:" + key;
                    card.Title = known ? lineage.DisplayName : L10n.T("？？？", "???");
                    card.Icon = known ? ResolveLineagePortrait(key) : null;
                    if (card.Icon == null && egg != null) card.Icon = egg.Icon;
                    if (!known) card.Body = L10n.T("血脉不明，蛋已保留", "Unknown bloodline. Egg kept.");
                    else if (nestFull) card.Body = L10n.T("巢已满", "Nest full");
                    else
                    {
                        card.Body = Gold(L10n.T("点击孵化", "Click to hatch"));
                        card.OnCardClick = delegate
                        {
                            PetNestHatchResult result;
                            string reason;
                            // commit-before-reveal：服务层先落档，成功后才把只读结果交演出层
                            bool ok = PetNestHatchService.TryHatchEgg(egg, out result, out reason);
                            NoteFailure(ok, reason);
                            if (ok && onHatched != null) onHatched(result);
                            if (refresh != null) refresh();
                        };
                    }
                    cards[key] = card;
                    page.Cards.Add(card);
                }
                card.Subtitle = RelicEggConfig.GetDisplayName() + (count > 1 ? " ×" + count : string.Empty);
            }
            return hatchable;
        }

        /// <summary>遗魂：够数的点一下凝蛋孵化，不够的画进度。按「离凝蛋还差多少」由近到远排。</summary>
        private static void AppendCondenseCards(
            PetNestPageContent page, Action refresh, Action<PetNestHatchResult> onHatched, bool nestFull)
        {
            int need = PetNestTuning.SoulsPerCondensedEgg;
            foreach (PetNestLineageInfo lineage in CollectSoulLedgerLines())
            {
                string key = lineage.LineageKey;
                int souls = PetNestService.GetSouls(key);
                PetNestCardData card = new PetNestCardData();
                card.Key = "souls:" + key;
                card.Title = lineage.DisplayName;
                card.Icon = ResolveLineagePortrait(key);
                page.Cards.Add(card);
                string amount = souls + " / " + need + L10n.T(" 遗魂", " souls");
                if (!PetNestHatchService.CanCondense(key))
                {
                    card.Progress = Math.Min(1f, souls / (float)need);
                    card.ProgressText = amount;
                    continue;
                }
                card.Subtitle = amount;
                if (nestFull) continue;
                card.Body = Gold(L10n.T("凝蛋孵化", "Condense and hatch"));
                card.OnCardClick = delegate
                {
                    PetNestHatchResult result;
                    string reason;
                    bool ok = PetNestHatchService.TryCondenseAndHatch(key, out result, out reason);
                    NoteFailure(ok, reason);
                    if (ok && onHatched != null) onHatched(result);
                    if (refresh != null) refresh();
                };
            }
        }

        /// <summary>
        /// 攒过遗魂的血脉，按距离凝蛋阈值由近到远排序。
        /// 只在打开孵化页时跑一次，血脉量级只有几十条，不是热路径。
        /// </summary>
        private static List<PetNestLineageInfo> CollectSoulLedgerLines()
        {
            IList<PetNestLineageInfo> lineages = PetNestLineageCatalog.All;
            List<PetNestLineageInfo> ledger = new List<PetNestLineageInfo>(lineages.Count);
            for (int i = 0; i < lineages.Count; i++)
            {
                PetNestLineageInfo lineage = lineages[i];
                if (lineage == null) continue;
                if (PetNestService.GetSouls(lineage.LineageKey) <= 0) continue;
                ledger.Add(lineage);
            }

            ledger.Sort(delegate (PetNestLineageInfo a, PetNestLineageInfo b)
            {
                int remainingA = PetNestTuning.SoulsPerCondensedEgg
                    - PetNestService.GetSouls(a.LineageKey);
                int remainingB = PetNestTuning.SoulsPerCondensedEgg
                    - PetNestService.GetSouls(b.LineageKey);
                if (remainingA != remainingB) return remainingA.CompareTo(remainingB);
                // 余量相同时按名字定序，避免同一份数据两次打开顺序不一样
                return string.Compare(a.DisplayName, b.DisplayName, StringComparison.Ordinal);
            });
            return ledger;
        }

        #endregion

        #region 元素

        /// <summary>官方七种元素的玩家可读名。</summary>
        private static string DescribeElement(ElementTypes element)
        {
            switch (element)
            {
                case ElementTypes.fire: return L10n.T("火", "Fire");
                case ElementTypes.poison: return L10n.T("毒", "Poison");
                case ElementTypes.electricity: return L10n.T("电", "Electric");
                case ElementTypes.space: return L10n.T("空间", "Space");
                case ElementTypes.ghost: return L10n.T("幽灵", "Ghost");
                case ElementTypes.ice: return L10n.T("冰", "Ice");
                default: return L10n.T("物理", "Physical");
            }
        }

        #endregion
    }
}
