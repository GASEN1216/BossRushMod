// 旧判式逐字副本（起点提交 3e06bdb4）：SetBonusManager 的冰霜 / 雷霆 TypeID 常量与成套式。SetTests 拿它和 GearSetRegistry 穷举比对。
// 龙裔 / 龙皇的旧式按名字认，就是「穿齐龙皇套不激活」的原因，2026-12-24 改按 TypeID，不留副本。

namespace BossRush
{
    internal static class LegacySets
    {
        private const int FROST_HELMET_TYPE_ID = 500053;  // 霜冠
        private const int FROST_ARMOR_TYPE_ID = 500054;   // 寒冰铠甲
        private const int THUNDER_HELMET_TYPE_ID = 500055; // 雷神之角
        private const int THUNDER_ARMOR_TYPE_ID = 500056;  // 雷霆战甲

        internal static bool FrostSet(int helmetId, int armorId)
        {
            bool newFrostSet = (helmetId == FROST_HELMET_TYPE_ID && armorId == FROST_ARMOR_TYPE_ID);
            return newFrostSet;
        }

        internal static bool ThunderSet(int helmetId, int armorId)
        {
            bool newThunderSet = (helmetId == THUNDER_HELMET_TYPE_ID && armorId == THUNDER_ARMOR_TYPE_ID);
            return newThunderSet;
        }
    }
}
