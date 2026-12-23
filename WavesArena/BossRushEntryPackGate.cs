// 竞技场入场判模式的拆分版门控（BossRushEntryFlow.DetermineBossRushEntryMode 第一句调这里）
//
// 白手起家 / 划地为营 / 血猎追击 / 宿命回响都在挑战模式包里。包没生效时一律进普通 Boss Rush；
// 到场开局那一次（context = SetupBossRushInDemoChallenge，每次到场只走一遍）主角背包里带着
// 阵营旗、血猎应答器或宿命回响信物，就提示一次要订阅哪个包（docs/design/workshop-split/README.md §3.4）。
// 判据与各模式自己的 DetectXxx 一致：只看背包，按 TypeID 找。合集版恒返回假，不做任何查找。

using System;

namespace BossRush
{
    internal static class BossRushEntryPackGate
    {
        internal static bool ChallengeOff(string context)
        {
            if (BossRushPacks.IsOn(BossRushPackIds.Challenge)) return false;
            if (string.Equals(context, "SetupBossRushInDemoChallenge", StringComparison.Ordinal) && CarriesChallengeEntryItem())
                BossRushPackNotices.BlockIfOff(BossRushPackIds.Challenge);
            return true;
        }

        private static bool CarriesChallengeEntryItem()
        {
            int[] flags = FactionFlagConfig.ALL_FLAG_TYPE_IDS;
            for (int i = 0; i < flags.Length; i++)
                if (ModeEntryInventory.FindFirstPlayerInventoryItemByTypeId(flags[i]) != null) return true;
            return ModeEntryInventory.FindFirstPlayerInventoryItemByTypeId(BloodhuntTransponderConfig.TYPE_ID) != null
                || ModeEntryInventory.FindFirstPlayerInventoryItemByTypeId(FateEchoRelicConfig.TYPE_ID) != null;
        }
    }
}
