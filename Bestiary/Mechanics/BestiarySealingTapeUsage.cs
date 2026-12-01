// ============================================================================
// BestiarySealingTapeUsage.cs - 封箱胶带（P11，名册 2.5 消耗品 BestiaryItemIds.SealingTape）：对着拟态用，现形并定住 5 秒
// ============================================================================
// 照兽潮号角（Bestiary/Events/BestiaryBeastTideHornUsage.cs）的写法：UsageBehavior 挂在物品上，私有成员绑定复用
//   ModeFItemConfigHelper.BindUsageUtilitiesToItem。接线：Integration/Bestiary/BestiaryItems.Configure 的消耗品分支一行调 Attach。
// 能用：主角自己用、正在正常官方出击里（百兽志这一趟开着）、身边 TapeRange（6 米）内有一只还活着的拟态（装着箱子的或刚现形的都算，
//   判据 BestiaryMechanicJudge.TapeApplies）。普通箱子旁边、身边没有拟态时不能用：官方 CharacterMainControl.UseItem 先问
//   UsageUtilities.IsUsable，不能用就推官方「无法使用」提示（UI_Item_NotUsable）、不读条、不扣数量。用掉一卷由官方 CA_UseItem 扣堆叠。
// 用上：最近的那只拟态现形（不扑人）、原地定住 TapeRootSeconds 秒，胶带渣一下 + 消耗品生效的中档打击感。只改这一趟的内存，不写存档。
// ============================================================================

using System;
using System.Collections.Generic;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    public sealed class BestiarySealingTapeUsage : UsageBehavior
    {
        /// <summary>官方读条时长（秒）：撕一段胶带、缠上去要一点时间，不是瞬发。</summary>
        internal const float UseSeconds = 1f;

        public override DisplaySettingsData DisplaySettings
        {
            get
            {
                return new DisplaySettingsData
                {
                    display = true,
                    description = L10n.T("使用：身边 6 米内有拟态时可用，缠住它，现形并定住 5 秒；普通箱子旁边用不了，也不扣。",
                        "Use: works when a mimic is within 6 m. Wraps it up, exposing it and holding it still for 5 s. Does nothing near an ordinary crate and isn't used up."),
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
            return raid != null && raid.CanTape(main.transform.position);
        }

        protected override void OnUse(Item item, object user)
        {
            if (!CanBeUsed(item, user)) return;
            try
            {
                BestiaryRaid raid = BestiaryRuntimeModule.Current.Raid;
                if (!raid.Tape(CharacterMainControl.Main.transform.position)) ModBehaviour.DevLog(BestiaryData.LogPrefix + "封箱胶带用上了，但这一刻身边没有拟态");
            }
            catch (Exception e)
            {
                Debug.LogWarning(BestiaryData.LogPrefix + "封箱胶带使用失败：" + e.Message);
            }
        }

        /// <summary>BestiaryItems.Configure 调：克隆源带过来的行为先清掉，再挂胶带自己的（重复调用结果一致）。</summary>
        internal static void Attach(Item item)
        {
            BestiarySealingTapeUsage behavior = item.GetComponent<BestiarySealingTapeUsage>();
            if (behavior == null) behavior = item.gameObject.AddComponent<BestiarySealingTapeUsage>();
            UsageUtilities usage = item.GetComponent<UsageUtilities>();
            if (usage == null) usage = item.gameObject.AddComponent<UsageUtilities>();
            if (usage.behaviors == null) usage.behaviors = new List<UsageBehavior>();
            else usage.behaviors.Clear();
            usage.behaviors.Add(behavior);
            ModeFItemConfigHelper.BindUsageUtilitiesToItem(item, usage, UseSeconds);
        }
    }
}
