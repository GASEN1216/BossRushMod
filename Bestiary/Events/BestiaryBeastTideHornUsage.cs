// ============================================================================
// BestiaryBeastTideHornUsage.cs - 兽潮号角（P8，名册 2.5 消耗品 BestiaryItemIds.BeastTideHorn）：吹响开一场兽潮
// ============================================================================
// 照 Tidegate 的使用行为写法：UsageBehavior 挂在物品上，私有成员绑定复用 ModeFItemConfigHelper.BindUsageUtilitiesToItem。
// 接线：Integration/Bestiary/BestiaryItems.Configure 的消耗品分支一行调 Attach（prefab、已发布 prefab 与实例都走那里，重复调用结果一致）。
// 能用：主角自己用、正在正常官方出击里（百兽志这一趟开着、没被模式冻结）、这一刻没有兽潮在跑（BestiaryRaid.CanStartHorde）。
//   官方 UsageUtilities.IsUsable 先判断能不能读条，CA_UseItem 读完后只按成功回执扣件。
// 吹响：BestiaryRaid.StartHornHorde（号角必开，不看巢穴主门槛与 20% 掷骰）。只改这一趟的内存，不写存档。
// ============================================================================

using System.Collections.Generic;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    public sealed class BestiaryBeastTideHornUsage : BestiaryCheckedUsage
    {
        /// <summary>官方读条时长（秒）：吹号角要一点时间，不是瞬发。</summary>
        internal const float UseSeconds = 2f;

        public override DisplaySettingsData DisplaySettings
        {
            get
            {
                string how = L10n.T("使用：吹响号角，引来一场兽潮。", "Use: sound the horn to draw a beast tide to the area.");
                return new DisplaySettingsData
                {
                    display = true,
                    description = BossRushCoop.IsClient ? how + "\n" + HostOnlyNote() : how,
                };
            }
        }

        public override bool CanBeUsed(Item item, object user)
        {
            if (item == null) return false;
            CharacterMainControl main = CharacterMainControl.Main;
            if (main == null || (user as CharacterMainControl) != main) return false;
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            BestiaryRaid raid = module != null ? module.Raid : null;
            return raid != null && raid.CanStartHorde;
        }

        internal override bool TryApply(Item item, CharacterMainControl user)
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            BestiaryRaid raid = module != null ? module.Raid : null;
            return raid != null && raid.StartHornHorde();
        }

        /// <summary>BestiaryItems.Configure 调：克隆源带过来的行为先清掉，再挂号角自己的（重复调用结果一致）。</summary>
        internal static void Attach(Item item)
        {
            BestiaryBeastTideHornUsage behavior = item.GetComponent<BestiaryBeastTideHornUsage>();
            if (behavior == null) behavior = item.gameObject.AddComponent<BestiaryBeastTideHornUsage>();
            UsageUtilities usage = item.GetComponent<UsageUtilities>();
            if (usage == null) usage = item.gameObject.AddComponent<UsageUtilities>();
            if (usage.behaviors == null) usage.behaviors = new List<UsageBehavior>();
            else usage.behaviors.Clear();
            usage.behaviors.Add(behavior);
            ModeFItemConfigHelper.BindUsageUtilitiesToItem(item, usage, UseSeconds);
        }
    }
}
