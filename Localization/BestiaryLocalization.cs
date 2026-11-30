// ============================================================================
// BestiaryLocalization.cs - 鸭科夫百兽志本地化的唯一注入入口
// ============================================================================
// 接线点：Integration/BossRushIntegrationRuntimeModule_ContentRegistration.cs 的 InjectLocalization_Extra_Integration()
// （启动时与切语言时都会走这条链，语言在注入那一刻解析）。
// 只注入官方会主动查表的键：家族 nameKey（BossRush_Bestiary_<id>），官方血条与击杀记录按它显示名字。
// 名字的中英文写在数据表里（Assets/Data/Bestiary.json），这里不另写一份。
// ============================================================================

using System;

namespace BossRush
{
    internal static class BestiaryLocalization
    {
        internal static void Inject()
        {
            try
            {
                BestiaryCatalogData catalog = BestiaryData.Catalog;
                foreach (BestiaryFamily family in catalog.Families)
                    LocalizationHelper.InjectLocalization(family.NameKey, L10n.T(family.NameCN, family.NameEN));
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 本地化注入失败: " + e.Message);
            }
        }
    }
}
