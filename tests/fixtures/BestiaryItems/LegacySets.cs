// 旧判式逐字副本（起点提交 3e06bdb4）：SetBonusManager 的冰霜 / 雷霆 TypeID 常量与成套式，DragonSetBonus 的四个名字片段与
// 头 / 甲的 if / else-if 判式（DevLog 与取物品的那几行去掉，判式本身一字不改）。SetTests 拿它和 GearSetRegistry 穷举比对。

namespace BossRush
{
    internal static class LegacySets
    {
        private const int FROST_HELMET_TYPE_ID = 500053;  // 霜冠
        private const int FROST_ARMOR_TYPE_ID = 500054;   // 寒冰铠甲
        private const int THUNDER_HELMET_TYPE_ID = 500055; // 雷神之角
        private const int THUNDER_ARMOR_TYPE_ID = 500056;  // 雷霆战甲

        private const string DRAGON_HELM_NAME = "龙头";
        private const string DRAGON_ARMOR_NAME = "龙甲";
        private const string DRAGON_KING_HELM_NAME = "龙王之冕";
        private const string DRAGON_KING_ARMOR_NAME = "龙王鳞铠";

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

        /// <summary>0 不是、1 龙头、2 龙王之冕（与 GearSetRegistry.DragonHelmKind 同编码，便于比较）。</summary>
        internal static int Helm(string helmNameRaw, string helmName)
        {
            bool hasDragonHelm = false;
            bool hasDragonKingHelm = false;
            // 检测标准龙头
            if ((!string.IsNullOrEmpty(helmNameRaw) && helmNameRaw.Contains(DRAGON_HELM_NAME)) ||
                (!string.IsNullOrEmpty(helmName) && helmName.Contains(DRAGON_HELM_NAME)))
            {
                hasDragonHelm = true;
            }
            // 检测龙王之冕
            else if ((!string.IsNullOrEmpty(helmNameRaw) && helmNameRaw.Contains(DRAGON_KING_HELM_NAME)) ||
                     (!string.IsNullOrEmpty(helmName) && helmName.Contains(DRAGON_KING_HELM_NAME)))
            {
                hasDragonKingHelm = true;
            }
            return hasDragonHelm ? 1 : hasDragonKingHelm ? 2 : 0;
        }

        internal static int Armor(string armorNameRaw, string armorName)
        {
            bool hasDragonArmor = false;
            bool hasDragonKingArmor = false;
            // 检测标准龙甲
            if ((!string.IsNullOrEmpty(armorNameRaw) && armorNameRaw.Contains(DRAGON_ARMOR_NAME)) ||
                (!string.IsNullOrEmpty(armorName) && armorName.Contains(DRAGON_ARMOR_NAME)))
            {
                hasDragonArmor = true;
            }
            // 检测龙王鳞铠
            else if ((!string.IsNullOrEmpty(armorNameRaw) && armorNameRaw.Contains(DRAGON_KING_ARMOR_NAME)) ||
                     (!string.IsNullOrEmpty(armorName) && armorName.Contains(DRAGON_KING_ARMOR_NAME)))
            {
                hasDragonKingArmor = true;
            }
            return hasDragonArmor ? 1 : hasDragonKingArmor ? 2 : 0;
        }

        /// <summary>原 CheckDragonSetStatus 的成套式：shouldBeActive 与 isDragonKing（传给 ActivateDragonSetBonus 的第二个参数）。</summary>
        internal static void Dragon(int helm, int armor, out bool shouldBeActive, out bool isDragonKing)
        {
            bool hasFullDragonSet = helm == 1 && armor == 1;
            bool hasFullDragonKingSet = helm == 2 && armor == 2;
            shouldBeActive = hasFullDragonSet || hasFullDragonKingSet;
            isDragonKing = hasFullDragonKingSet;
        }
    }
}
