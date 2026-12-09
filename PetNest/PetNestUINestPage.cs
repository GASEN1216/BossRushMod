// ============================================================================
// PetNestUINestPage.cs - 伙伴页的文案与取数
// ============================================================================
// 2026-12-03 伙伴页改成「头像盒子 + 立绘 + 属性卡」（PetNestUIPartnerPage.cs / PetNestUIPartnerSheet.cs），
// 本文件只剩那两份用的文案、排序与放生名单，不画界面、不写存档。
// 与 PetNestUIPages.cs 是同一个 partial 类，拆开只为行数预算；本文件同样**不创建 canvas、不碰 sortingOrder**。
// ============================================================================

using System;
using System.Collections.Generic;

namespace BossRush
{
    internal static partial class PetNestUIPages
    {
        #region 属性卡文案

        /// <summary>名字下面那行：元素；起过名字的再写上血脉。炫彩与异色已经写在名字里。</summary>
        internal static string DescribeKind(PetNestPetRecord pet, PetNestLineageInfo lineage)
        {
            string element = lineage != null ? DescribeElement(lineage.Element) + L10n.T("系", string.Empty) : string.Empty;
            if (string.IsNullOrEmpty(pet.displayName)) return element;
            return (element.Length > 0 ? element + " · " : string.Empty) + LineageName(pet.lineageKey);
        }

        /// <summary>跟你有多亲、在一起多久了。</summary>
        internal static string DescribeBond(PetNestPetRecord pet)
        {
            int days = PetNestBond.DaysTogether(pet);
            string text = PetNestBond.Describe(pet);
            return days > 0 ? text + L10n.T(" · 相伴 " + days + " 天", " · " + days + (days == 1 ? " day together" : " days together")) : text;
        }

        /// <summary>性格名 + 一句它会怎么做。</summary>
        internal static string DescribeNature(PetNestPetRecord pet)
        {
            return Lead(PetNestLocalization.DescribePersonality(pet.personalityId))
                + PetNestLocalization.DescribePersonalityEffect(pet.personalityId);
        }

        /// <summary>出身只写名字：加了多少已经画在六维图上。</summary>
        internal static string DescribeTalents(PetNestPetRecord pet)
        {
            string names = string.Empty;
            for (int i = 0; pet.talents != null && i < pet.talents.Count; i++)
            {
                if (pet.talents[i] == null) continue;
                string full = PetNestLocalization.DescribeTalent(pet.talents[i]);
                int cut = full.IndexOf(" · ", StringComparison.Ordinal);
                names += (names.Length > 0 ? L10n.T("、", ", ") : string.Empty) + (cut > 0 ? full.Substring(0, cut) : full);
            }
            return Lead(L10n.T("天生", "Born")) + (names.Length > 0 ? names : L10n.T("平平常常", "ordinary"));
        }

        private static string Lead(string text)
        {
            return "<b><color=#" + UnityEngine.ColorUtility.ToHtmlStringRGB(BossRushUIColors.TextPrimary) + ">" + text + "</color></b>  ";
        }

        /// <summary>喂食那格写什么、现在能不能喂。</summary>
        internal static bool DescribeFood(PetNestPetRecord pet, bool reachable, out string note)
        {
            note = L10n.T("不在身边", "Not here");
            if (!reachable) return false;
            int minutes = PetNestCareService.FeedCooldownMinutesLeft(pet);
            if (minutes > 0)
            {
                note = L10n.T("还饱着 · " + minutes + " 分钟", "Full · " + minutes + " min");
                return false;
            }
            string food = PetNestCareService.NextFoodName();
            note = food ?? L10n.T("背包里没吃的", "No food in your pack");
            return food != null;
        }

        /// <summary>献魂那格写什么、现在能不能献。一次补满这一级，每只崽每天一次。</summary>
        internal static bool DescribeSoulFeed(PetNestPetRecord pet, bool home, out string note)
        {
            if (PetNestProgressionService.IsAdult(pet))
            {
                note = L10n.T("长成了", "Fully grown");
                return false;
            }
            if (!home || pet.state == (int)PetNestPetState.OnExpedition)
            {
                note = L10n.T("回家再献", "Only at home");
                return false;
            }
            if (PetNestService.SoulFeedDayStamp() <= 0L)
            {
                note = L10n.T("等天亮", "Wait a while");
                return false;
            }
            if (PetNestService.SoulFedToday(pet))
            {
                note = L10n.T("今天献过了", "Done for today");
                return false;
            }
            int cost = PetNestService.SoulFeedCost(pet);
            int souls = PetNestService.GetSouls(pet.lineageKey);
            if (souls < cost)
            {
                note = L10n.T("还差 " + (cost - souls) + " 遗魂", (cost - souls) + " souls short");
                return false;
            }
            note = L10n.T("花 " + cost + " · 升一级", cost + " souls · +1 level");
            return true;
        }

        internal static string DescribeEmptyNest()
        {
            return L10n.T("打倒 Boss，把它留下的遗种带回来孵。", "Beat a boss and bring its relic home to hatch.");
        }

        #endregion

        #region 外出

        /// <summary>能不能让它自己出门；不能时给一句能放进按钮位置的短话。</summary>
        internal static bool DescribeSendOut(PetNestPetRecord pet, out string note)
        {
            note = null;
            string reason;
            int used, cap;
            if (!PetNestExpeditionService.CanDepart(pet, out reason))
                note = string.Equals(reason, "backpack_not_empty", StringComparison.Ordinal)
                    ? L10n.T("背包没清空", "Bag not empty") : L10n.T("走不开", "Busy");
            else if (!PetNestExpeditionSlots.HasFreeSlot(out used, out cap))
                note = L10n.T(used + " 只在外面", used + " already out");
            return note == null;
        }

        /// <summary>
        /// 这只崽当前这一趟的记录：按崽身上锁定的外出 id 找。上一趟已结算、还没看过的记录会留在表里，
        /// 刚回来又被派出去时按 petId 会先撞上旧的那条（审查 CR-2026-10-18-007）；锁定 id 缺失时退回找未结算的。
        /// </summary>
        internal static PetNestExpeditionRecord FindActiveExpedition(PetNestPetRecord pet)
        {
            if (pet == null) return null;
            List<PetNestExpeditionRecord> records = PetNestExpeditionService.Records;
            string lockedId = pet.lockedByExpeditionId;
            PetNestExpeditionRecord unsettled = null;
            for (int i = 0; i < records.Count; i++)
            {
                PetNestExpeditionRecord record = records[i];
                if (record == null || !string.Equals(record.petId, pet.id, StringComparison.Ordinal)) continue;
                if (!string.IsNullOrEmpty(lockedId) && string.Equals(record.id, lockedId, StringComparison.Ordinal)) return record;
                if (unsettled == null && !record.settled) unsettled = record;
            }
            return unsettled;
        }

        /// <summary>头像上的倒计时：「8 分」「40 秒」。</summary>
        internal static string DescribeTripLeftShort(PetNestExpeditionRecord trip)
        {
            TimeSpan left = TimeSpan.FromTicks(Math.Max(0L, PetNestExpeditionService.GetRemainingTicks(trip)));
            if (left.TotalSeconds < 60d) return (int)left.TotalSeconds + L10n.T(" 秒", "s");
            return (int)Math.Ceiling(left.TotalMinutes) + L10n.T(" 分", "m");
        }

        /// <summary>属性卡里的倒计时：「还有 8 分钟到家」。</summary>
        internal static string DescribeTripLeft(PetNestExpeditionRecord trip)
        {
            long remaining = PetNestExpeditionService.GetRemainingTicks(trip);
            if (trip.settled || remaining <= 0L) return L10n.T("到家了，等你回去", "Home already, waiting for you");
            TimeSpan left = TimeSpan.FromTicks(remaining);
            return left.TotalSeconds < 60d
                ? L10n.T("还有 " + (int)left.TotalSeconds + " 秒到家", "Home in " + (int)left.TotalSeconds + "s")
                : L10n.T("还有 " + (int)Math.Ceiling(left.TotalMinutes) + " 分钟到家", "Home in " + (int)Math.Ceiling(left.TotalMinutes) + " min");
        }

        /// <summary>走了多远，0–1（出发到返回的现实时间）。</summary>
        internal static float TripProgress(PetNestExpeditionRecord trip)
        {
            long total = trip.returnTicks - trip.departTicks;
            if (total <= 0L) return 1f;
            return Math.Max(0f, Math.Min(1f, 1f - PetNestExpeditionService.GetRemainingTicks(trip) / (float)total));
        }

        /// <summary>这条路能带回什么；数值全部取结算用的同一份。</summary>
        internal static string DescribeTripGain(PetNestTripTier tier)
        {
            int cashMin, cashMax;
            PetNestExpeditionService.GetCashRange(tier, out cashMin, out cashMax);
            string text = L10n.T("现金 ", "Cash ") + cashMin + "–" + cashMax
                + L10n.T("，遗魂 ", ", souls ") + PetNestExpeditionService.GetSoulReward(tier)
                + L10n.T("，经验 ", ", exp ") + PetNestExpeditionService.GetExpeditionExpReward(tier);
            int quality = PetNestExpeditionService.GetLootQuality(tier);
            int count = PetNestExpeditionService.GetLootCount(tier);
            if (quality > 0 && count > 0)
            {
                text += L10n.T("\n还会叼回 " + count + " 件品质 " + quality + " 的东西", "\nAlso brings back " + count + " quality " + quality + " item");
            }
            if (tier == PetNestTripTier.Long) text += L10n.T("，有时是一枚遗种蛋", ", sometimes a relic egg");
            return text;
        }

        /// <summary>现实时长（小时）→ 「10 分钟」「1 小时」。</summary>
        internal static string FormatDuration(double hours)
        {
            int minutes = (int)Math.Round(hours * 60d);
            if (minutes < 60) return minutes + L10n.T(" 分钟", " min");
            if (minutes % 60 == 0) return (minutes / 60) + L10n.T(" 小时", "h");
            return (minutes / 60) + L10n.T(" 小时 ", "h ") + (minutes % 60) + L10n.T(" 分钟", "m");
        }

        #endregion

        #region 排序

        internal static List<PetNestPetRecord> SortPets(List<PetNestPetRecord> pets, PetNestSortMode mode)
        {
            List<PetNestPetRecord> ordered = new List<PetNestPetRecord>(pets.Count);
            for (int i = 0; i < pets.Count; i++) if (pets[i] != null) ordered.Add(pets[i]);
            if (mode == PetNestSortMode.Arrival) return ordered;
            // 稳定排序：同分时保持入巢顺序（List.Sort 不稳定，带上原下标比较）
            Dictionary<PetNestPetRecord, int> arrival = new Dictionary<PetNestPetRecord, int>(ordered.Count);
            for (int i = 0; i < ordered.Count; i++) arrival[ordered[i]] = i;
            ordered.Sort(delegate (PetNestPetRecord a, PetNestPetRecord b)
            {
                int c = 0;
                if (mode == PetNestSortMode.Level) c = b.level.CompareTo(a.level);
                else if (mode == PetNestSortMode.Lineage)
                    c = string.Compare(LineageName(a.lineageKey), LineageName(b.lineageKey), StringComparison.Ordinal);
                else if (mode == PetNestSortMode.Rarity) c = RarityScore(b).CompareTo(RarityScore(a));
                return c != 0 ? c : arrival[a].CompareTo(arrival[b]);
            });
            return ordered;
        }

        private static int RarityScore(PetNestPetRecord pet)
        {
            return (pet.shiny ? 4 : 0) + (PetNestChroma.HasChroma(pet) ? 2 : 0) + (pet.favorite ? 1 : 0);
        }

        internal static string DescribeSortMode(PetNestSortMode mode)
        {
            switch (mode)
            {
                case PetNestSortMode.Level: return L10n.T("按等级", "By level");
                case PetNestSortMode.Lineage: return L10n.T("按血脉", "By blood");
                case PetNestSortMode.Rarity: return L10n.T("按稀有", "By rarity");
                default: return L10n.T("按先后", "By arrival");
            }
        }

        #endregion

        #region 整理

        /// <summary>这只为什么不能放生；能放生返回 null。</summary>
        internal static string DescribeReleaseRefusal(PetNestPetRecord pet)
        {
            if (pet == null) return null;
            if (pet.state == (int)PetNestPetState.OnExpedition) return L10n.T("它还在外面", "It's still out");
            if (PetNestService.HasBackpackItems(pet)) return L10n.T("它背着东西，先取出来", "Empty its backpack first");
            return pet.favorite ? L10n.T("这只点了星星，不能送走", "It's starred, so it stays") : null;
        }

        /// <summary>
        /// 整理时的两份名单：已经挑中的、可以一键挑出的普通崽。
        /// 异色 / 炫彩和跟着你的那只不进一键名单，要自己点（2026-09-23 复核第 11 项）。
        /// </summary>
        internal static void CollectReleaseTargets(HashSet<string> selection, List<string> picked, List<string> common)
        {
            string deployedId = PetNestService.Nest.deployedPetId;
            List<PetNestPetRecord> pets = PetNestService.Pets;
            for (int i = 0; i < pets.Count; i++)
            {
                PetNestPetRecord pet = pets[i];
                if (pet == null || DescribeReleaseRefusal(pet) != null) continue;
                if (selection.Contains(pet.id)) picked.Add(pet.id);
                if (!pet.shiny && !PetNestChroma.HasChroma(pet) && !string.Equals(pet.id, deployedId, StringComparison.Ordinal)) common.Add(pet.id);
            }
        }

        #endregion

        #region 放生确认文案（弹窗本身是共享 BossRushConfirmDialog，由 PetNestUI.ConfirmRelease 打开）

        /// <summary>批量放生的确认页最多点名几只，其余并成「等 N 只」。</summary>
        private const int MaxReleaseListed = 6;

        /// <summary>
        /// 单只写装饰名；多只写「N 只：甲、乙、丙……等 M 只」，最多点名 MaxReleaseListed 只。
        /// 名单一律用装饰名（炫彩渐变 / 异色金字），跟着你的崽后面标「（跟着你）」（2026-09-23 复核第 11 项：旧写法是裸名、只列 4 只）。
        /// </summary>
        internal static string DescribeReleaseTargets(List<PetNestPetRecord> pets)
        {
            string deployedId = PetNestService.Nest.deployedPetId;
            if (pets.Count == 1) return DescribeReleaseTarget(pets[0], deployedId);
            string names = string.Empty;
            int listed = 0;
            for (int i = 0; i < pets.Count && listed < MaxReleaseListed; i++)
            {
                if (pets[i] == null) continue;
                if (listed > 0) names += L10n.T("、", ", ");
                names += DescribeReleaseTarget(pets[i], deployedId);
                listed++;
            }
            if (pets.Count > listed)
            {
                names += L10n.T("……等 " + pets.Count + " 只", " ... " + pets.Count + " in total");
            }
            return L10n.T(pets.Count + " 只：", pets.Count + " hatchlings: ") + names;
        }

        private static string DescribeReleaseTarget(PetNestPetRecord pet, string deployedId)
        {
            if (pet == null) return string.Empty;
            string name = PetNestService.GetDecoratedPetName(pet);
            if (string.Equals(pet.id, deployedId, StringComparison.Ordinal))
            {
                name += L10n.T("（跟着你）", " (with you)");
            }
            return name;
        }

        /// <summary>名单里的稀有崽与跟着你的崽单独点一行；都没有时返回 null（弹窗不画这一行）。</summary>
        internal static string DescribeReleaseRareTargets(List<PetNestPetRecord> pets)
        {
            int shiny = 0, chroma = 0, deployed = 0;
            string deployedId = PetNestService.Nest.deployedPetId;
            for (int i = 0; i < pets.Count; i++)
            {
                PetNestPetRecord pet = pets[i];
                if (pet == null) continue;
                if (pet.shiny) shiny++;
                if (PetNestChroma.HasChroma(pet)) chroma++;
                if (string.Equals(pet.id, deployedId, StringComparison.Ordinal)) deployed++;
            }
            if (shiny == 0 && chroma == 0 && deployed == 0) return null;
            string cn = "注意：名单里有", en = "Heads up: this includes";
            bool first = true;
            if (shiny > 0) { cn += " 异色 " + shiny + " 只"; en += " " + shiny + " shiny"; first = false; }
            if (chroma > 0) { cn += (first ? " " : "、") + "炫彩 " + chroma + " 只"; en += (first ? " " : ", ") + chroma + " chroma"; first = false; }
            if (deployed > 0) { cn += (first ? " " : "、") + "跟着你的 " + deployed + " 只"; en += (first ? " " : ", ") + deployed + " deployed"; }
            return L10n.T(cn, en + ".");
        }

        #endregion
    }
}
