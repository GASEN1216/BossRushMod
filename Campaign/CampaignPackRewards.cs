// 鸭王征程：拆分版缺包时的奖励替换
//
// 引导与章节奖励里的入场物（遗种蛋、尸潮邀请函、便携安全区装置）所在包没生效时，换成等价现金：
// 官方现金物品（EconomyManager.CashItemID，堆叠数就是金额），价值取各物品配置里写死的常量。
// 其余奖励（熔石、冷淬液、种子……）照发：物品始终登记（docs/design/workshop-split/README.md §3.4）。
// 别的入场物（阵营旗、血猎应答器）只出现在同包的引导 / 章节里，包没生效时那一条整条不登记，不会走到这里。
// 现金仍走 OfficialQuestProjection 的物品交付事务（和其它奖励一起建、一起回滚），征程客户端自己不发钱。
// 合集版原样返回同一个数组。

using System;

namespace BossRush
{
    internal static class CampaignPackRewards
    {
        internal static OfficialQuestItemStack[] Substitute(OfficialQuestItemStack[] items)
        {
            if (items == null || !BossRushPacks.IsSplitEdition) return items;
            OfficialQuestItemStack[] result = null;
            for (int i = 0; i < items.Length; i++)
            {
                int value = EntryItemValue(items[i].TypeId);
                if (value <= 0 || BossRushPacks.IsItemOn(items[i].TypeId)) continue;
                if (result == null) result = (OfficialQuestItemStack[])items.Clone();
                result[i] = new OfficialQuestItemStack(Duckov.Economy.EconomyManager.CashItemID, value * Math.Max(1, items[i].Count));
            }
            return result ?? items;
        }

        private static int EntryItemValue(int typeId)
        {
            switch (typeId)
            {
                case BossRushItemIds.RelicEgg: return RelicEggConfig.VALUE;
                case BossRushItemIds.ZombieTideInvitation: return ZombieTideInvitationConfig.DEFAULT_PRICE;
                case BossRushItemIds.PortableSafeZoneDevice: return PortableSafeZoneDeviceConfig.VALUE;
                default: return 0;
            }
        }
    }
}
