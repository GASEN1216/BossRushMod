// ============================================================================
// BestiaryConsumableUsage.cs - 百兽志 12 种消耗品的官方使用入口（PC1；照 P8 兽潮号角 BestiaryBeastTideHornUsage 的写法）
// ============================================================================
// 一个 UsageBehavior 管 12 件：按物品自己的 TypeID 认是哪一件（BestiaryConsumableRules.KindOf），不在组件上存序列化字段。
// 接线：Integration/Bestiary/BestiaryItems.Configure 的消耗品分支一行调 Attach（prefab、已发布 prefab 与实例都走那里，重复调用结果一致）。
// 能不能用：BestiaryConsumableRuntime.Verdict → BestiaryConsumableRules.Judge。不能用时官方不读条、不扣数量（UsageUtilities.IsUsable
//   先问 CanBeUsed）；原因写在说明的使用行里（DisplaySettings 每次显示时现算），不往右侧推提示（CanBeUsed 被界面一直轮询）。
// CA_UseItem 完成时通过 BestiaryCheckedUsage 读取效果回执，成功后才继续执行官方扣件。
// ============================================================================

using System;
using System.Collections.Generic;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    /// <summary>百兽志耗材通过官方 Item.Use 分发，用真实效果回执决定是否执行官方扣件。</summary>
    public abstract class BestiaryCheckedUsage : UsageBehavior
    {
        private enum Completion { Idle, Pending, Failed, Applied }
        private Completion completion;

        internal static bool Handles(int typeId)
        {
            return typeId >= BestiaryItemIds.ConsumableFirst && typeId < BestiaryItemIds.EquipmentFirst;
        }

        internal static bool FinishItemUse(Item item, object user, bool inBaseLevel)
        {
            if (!Handles(item.TypeID))
            {
                item.Use(user, inBaseLevel);
                return true;
            }

            BestiaryCheckedUsage usage = item.GetComponent<BestiaryCheckedUsage>();
            if (usage != null && usage.Complete(item, user, inBaseLevel)) return true;
            try
            {
                Duckov.UI.NotificationText.Push(L10n.T("效果未生效，物品已保留。", "The effect failed. The item was kept."));
            }
            catch (Exception e) { ModBehaviour.DevLog(BestiaryConsumableRuntime.LogPrefix + "提示失败：" + e.Message); }
            return false;
        }

        private bool Complete(Item item, object user, bool inBaseLevel)
        {
            if (completion != Completion.Idle) return false;
            completion = Completion.Pending;
            bool applied;
            try
            {
                if (CanBeUsed(item, user)) item.Use(user, inBaseLevel);
            }
            catch (Exception e) { Debug.LogWarning(BestiaryConsumableRuntime.LogPrefix + "物品使用失败：" + e.Message); }
            finally
            {
                applied = completion == Completion.Applied;
                completion = Completion.Idle;
            }
            return applied;
        }

        protected sealed override void OnUse(Item item, object user)
        {
            if (completion == Completion.Failed || completion == Completion.Applied || !CanBeUsed(item, user)) return;
            if (completion == Completion.Pending) completion = Completion.Failed;
            try
            {
                if (TryApply(item, (CharacterMainControl)user) && completion == Completion.Failed) completion = Completion.Applied;
            }
            catch (Exception e) { Debug.LogWarning(BestiaryConsumableRuntime.LogPrefix + "效果执行失败：" + e.Message); }
        }

        internal abstract bool TryApply(Item item, CharacterMainControl user);

        /// <summary>联机客机用不了时写在说明里的那一句（消耗品与号角共用）。</summary>
        internal static string HostOnlyNote()
        {
            return L10n.T("联机时只有房主能用。", "In co-op, only the host can use this.");
        }
    }

    public sealed class BestiaryConsumableUsage : BestiaryCheckedUsage
    {
        /// <summary>官方读条时长（秒）：抹、贴、撒、插都要一点时间；巢穴信物与诱饵是收好 / 拆开，同样 1 秒。</summary>
        internal const float UseSeconds = 1f;

        /// <summary>挂在哪件物品上（同一个物体上的官方 Item；第一次显示说明时取一次）。</summary>
        private Item self;

        public override DisplaySettingsData DisplaySettings
        {
            get
            {
                if (self == null) self = GetComponent<Item>();
                BestiaryConsumable kind = self != null ? BestiaryConsumableRules.KindOf(self.TypeID) : BestiaryConsumable.None;
                return new DisplaySettingsData { display = true, description = Describe(kind, Verdict(kind, CharacterMainControl.Main)) };
            }
        }

        public override bool CanBeUsed(Item item, object user)
        {
            if (item == null) return false;
            return Verdict(BestiaryConsumableRules.KindOf(item.TypeID), user as CharacterMainControl) == BestiaryUseVerdict.Use;
        }

        internal override bool TryApply(Item item, CharacterMainControl user)
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            return module != null && module.Consumables.Use(BestiaryConsumableRules.KindOf(item.TypeID), user);
        }

        private static BestiaryUseVerdict Verdict(BestiaryConsumable kind, CharacterMainControl user)
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            if (module == null || kind == BestiaryConsumable.None) return BestiaryUseVerdict.NotMain;
            return module.Consumables.Verdict(kind, user, Time.time);
        }

        /// <summary>说明里的使用行：怎么用，后面跟上现在用不了的原因。</summary>
        internal static string Describe(BestiaryConsumable kind, BestiaryUseVerdict verdict)
        {
            string how;
            switch (kind)
            {
                case BestiaryConsumable.SeedBait: how = L10n.T("使用：撒在脚下。", "Use: scatter at your feet."); break;
                case BestiaryConsumable.SpikeTrap: how = L10n.T("使用：放在脚下。", "Use: set it at your feet."); break;
                case BestiaryConsumable.BeeswaxCandle: how = L10n.T("使用：点着放在脚下。", "Use: light it at your feet."); break;
                case BestiaryConsumable.LightningStake: how = L10n.T("使用：插在脚下。", "Use: plant it at your feet."); break;
                case BestiaryConsumable.RepellentSmoke: how = L10n.T("使用：点着，烟跟着你走。", "Use: light it; the smoke follows you."); break;
                case BestiaryConsumable.Lure: how = L10n.T("使用：这一趟出击里生效。", "Use: works for this raid."); break;
                case BestiaryConsumable.LairToken: how = L10n.T("使用：下一趟出击生效。", "Use: takes effect on your next raid."); break;
                default: how = L10n.T("使用：马上生效。", "Use: takes effect at once."); break;
            }
            string why = null;
            switch (verdict)
            {
                case BestiaryUseVerdict.NotInRaid: why = L10n.T("只能在出击里用。", "Only usable on a raid."); break;
                case BestiaryUseVerdict.AlreadyActive:
                    why = kind == BestiaryConsumable.Lure ? L10n.T("这一趟已经用过了。", "Already used this raid.") : L10n.T("正在生效。", "Already active.");
                    break;
                case BestiaryUseVerdict.RareAlreadyOut: why = L10n.T("这一趟的稀客已经露过面了。", "This raid's rare visitor has already shown up."); break;
                case BestiaryUseVerdict.NoRareHere: why = L10n.T("这片地界引不来稀客。", "No rare visitors answer a lure in this area."); break;
                case BestiaryUseVerdict.LedgerUnavailable: why = L10n.T("眼下腾不出手，稍后再试。", "Can't use this right now. Try again in a moment."); break;
                case BestiaryUseVerdict.TokenPending: why = L10n.T("已有一枚信物在等下一趟。", "A token is already waiting for your next raid."); break;
                case BestiaryUseVerdict.TrapsFull: why = L10n.T("已经放了 3 个。", "Three are already set."); break;
                case BestiaryUseVerdict.HostOnly: why = HostOnlyNote(); break;
            }
            return why == null ? how : how + "\n" + why;
        }

        /// <summary>BestiaryItems.Configure 调：克隆源带过来的行为先清掉，再挂这一个（重复调用结果一致）。</summary>
        internal static void Attach(Item item)
        {
            BestiaryConsumableUsage behavior = item.GetComponent<BestiaryConsumableUsage>();
            if (behavior == null) behavior = item.gameObject.AddComponent<BestiaryConsumableUsage>();
            behavior.self = item;
            UsageUtilities usage = item.GetComponent<UsageUtilities>();
            if (usage == null) usage = item.gameObject.AddComponent<UsageUtilities>();
            if (usage.behaviors == null) usage.behaviors = new List<UsageBehavior>();
            else usage.behaviors.Clear();
            usage.behaviors.Add(behavior);
            ModeFItemConfigHelper.BindUsageUtilitiesToItem(item, usage, UseSeconds);
        }
    }
}
