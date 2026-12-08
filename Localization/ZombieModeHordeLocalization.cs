// ============================================================================
// ZombieModeHordeLocalization.cs - 丧尸模式尸团与组合技本地化的唯一 source of truth
// ============================================================================
// 形态照 Localization/DailyReportLocalization.cs：独立文件，不继续膨胀
// LocalizationInjector.cs。接线点是 LocalizationInjector.InjectZombieModeLocalization()。
//
// 文案只写玩家看到的东西：尸团的名字、集结时的一句、散掉 / 打垮时的一句、
// 组合技出手时丧尸头顶冒的字。不讲机制、不教玩家怎么打。
// ============================================================================

using System.Collections.Generic;

namespace BossRush
{
    /// <summary>尸团与组合技本地化键的注入入口。</summary>
    public static class ZombieModeHordeLocalization
    {
        private const string Prefix = "BossRush_ZombieMode_Horde_";

        /// <summary>把全部尸团键注入官方本地化表。</summary>
        public static void Inject()
        {
            Dictionary<string, string> map = new Dictionary<string, string>();
            Add(map, "Name_Wall", "尸墙", "Corpse Wall");
            Add(map, "Name_Snake", "尸蛇", "Corpse Serpent");
            Add(map, "Name_Ball", "尸球", "Corpse Ball");
            Add(map, "Name_Mountain", "尸山", "Corpse Mound");
            Add(map, "HudGathering", "{0}正在集结", "{0} is gathering");
            Add(map, "Scattered", "尸群散了", "The horde breaks apart");
            Add(map, "Defeated", "尸团崩塌", "The horde collapses");
            Add(map, "Combo_Cannonball", "扔！", "Throw!");
            Add(map, "Combo_Vault", "上！", "Up!");
            Add(map, "Combo_Ignite", "烧！", "Burn!");
            Add(map, "Combo_Encircle", "围！", "Surround!");
            LocalizationHelper.InjectLocalizations(map);
        }

        private static void Add(Dictionary<string, string> map, string suffix, string cn, string en)
        {
            map[Prefix + suffix] = L10n.T(cn, en);
        }
    }
}
