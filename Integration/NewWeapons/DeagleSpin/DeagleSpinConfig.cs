// ============================================================================
// DeagleSpinConfig.cs - 孤鹰回旋：沙漠之鹰转枪模组（500521）的编号、数值与文案
// ============================================================================
// 捐赠者「卢敖」的构想：腰射更稳、换弹更快、弹匣固定一发、射程与爆头更强，换弹时枪在掌心转一圈。
// 只能装进沙漠之鹰（官方 785）的特殊槽；官方沙鹰没有这个槽，由 DeagleSpinItem 补上。
// 数值口径（owner 2026-12-22 定）：
//   身体 28.5 → 40，暴击倍率 1.6 → 3.8，无甲爆头 152（捐赠者要求至少 100，只高不低）；
//   换弹 3.0 → 1.2 秒，给转枪留出看得清的时间；算上换弹每秒爆头约 127，介于 AK-47（118）与 MK-47（142）之间。
//   换弹用 PercentageMultiply：和快速弹匣、重铸相乘，不会相加到 0 以下。
//   弹匣用「×0 再 +1」两条修正，排在扩容弹匣与重铸之后算，所以永远正好 1，不显示在属性栏里。
// ============================================================================

using ItemStatsSystem;
using ItemStatsSystem.Stats;

namespace BossRush
{
    internal static class DeagleSpinConfig
    {
        internal const int TypeId = BossRushItemIds.DeagleSpinModule;
        /// <summary>官方沙漠之鹰。</summary>
        internal const int OfficialDeagleTypeId = 785;
        /// <summary>官方「格力克三连发模组」，克隆源：标签、重量、外观都是现成的特殊配件。</summary>
        internal const int OfficialModuleTypeId = 1293;
        /// <summary>官方格力克：它有特殊槽，槽位图标从这里借。</summary>
        internal const int OfficialSlotSourceTypeId = 254;

        internal const string PrefabName = "BossRush_DeagleSpinModule";
        internal const string NameKey = "BossRush_DeagleSpinModule";
        internal const string LogPrefix = "[DeagleSpin] ";

        internal const string SlotKey = "Special";
        internal const string SpecialAccTag = "SpecialAcc";
        /// <summary>本 Mod 自建的专用标签，命名照官方 Acc_Glick / Acc_M14。</summary>
        internal const string DeagleTag = "Acc_Desert";

        /// <summary>品质码照官方模组（93–95）放在 1–8 档之外，随机奖池按档位抽取时抽不到。</summary>
        internal const int QualityCode = 96;
        /// <summary>价值 5000，商人回收 2500，低于一套材料（3135），造出来转手不赚钱。</summary>
        internal const int ItemValue = 5000;

        internal const float DamageAdd = 11.5f;
        internal const float CritFactorAdd = 2.2f;
        internal const float ReloadTimeMultiply = -0.6f;
        internal const float BulletDistanceAdd = 8f;
        internal const float DamageOverDistanceAdd = 0.5f;
        internal const float HipScatterPercent = -0.6f;
        internal const float ArmorPiercingAdd = 1f;
        internal const int FixedCapacity = 1;
        /// <summary>大于官方三种修正的默认顺序（0 / 100 / 200），保证最后算。</summary>
        internal const int CapacityZeroOrder = 1000;
        internal const int CapacityFixOrder = 1001;

        internal const string DisplayNameCN = "孤鹰回旋";
        internal const string DisplayNameEN = "Lone Eagle";

        internal static string DisplayName { get { return L10n.T(DisplayNameCN, DisplayNameEN); } }

        internal static string DescriptionCN
        {
            get { return DonorItems.WithTagCN("老友卢敖留下的转枪改件。装进沙漠之鹰后，一次只压一发，开火后在掌心旋一圈便重新上膛。腰射更稳，弹道更远，正中眉心时尤其要命。"); }
        }

        internal static string DescriptionEN
        {
            get { return DonorItems.WithTagEN("A spin-kit passed down from old friend Lu Ao. Fitted to a Desert Eagle, it chambers one round at a time—fire, roll it once round your palm, and the next is seated. Steadier from the hip, longer reach, and vicious on a clean headshot."); }
        }

        internal static string Description { get { return L10n.T(DescriptionCN, DescriptionEN); } }

        /// <summary>装上模组后的全部修正。target 都是 Parent：只改插着它的那把枪。</summary>
        internal static ModifierDescription[] BuildModifiers()
        {
            return new[]
            {
                new ModifierDescription(ModifierTarget.Parent, "Damage", ModifierType.Add, DamageAdd),
                new ModifierDescription(ModifierTarget.Parent, "CritDamageFactor", ModifierType.Add, CritFactorAdd),
                new ModifierDescription(ModifierTarget.Parent, "ReloadTime", ModifierType.PercentageMultiply, ReloadTimeMultiply),
                new ModifierDescription(ModifierTarget.Parent, "BulletDistance", ModifierType.Add, BulletDistanceAdd),
                new ModifierDescription(ModifierTarget.Parent, "DmgOverDistance", ModifierType.Add, DamageOverDistanceAdd),
                new ModifierDescription(ModifierTarget.Parent, "ScatterFactor", ModifierType.PercentageAdd, HipScatterPercent),
                new ModifierDescription(ModifierTarget.Parent, "ArmorPiercing", ModifierType.Add, ArmorPiercingAdd),
                new ModifierDescription(ModifierTarget.Parent, "Capacity", ModifierType.PercentageMultiply, -1f, true, CapacityZeroOrder),
                new ModifierDescription(ModifierTarget.Parent, "Capacity", ModifierType.Add, FixedCapacity, true, CapacityFixOrder),
            };
        }

        /// <summary>官方描述固定查 DisplayNameRaw + "_Desc"；切语言时随内容本地化链重注入。</summary>
        internal static void InjectLocalization()
        {
            string name = DisplayName;
            string desc = Description;
            LocalizationHelper.InjectLocalization(NameKey, name);
            LocalizationHelper.InjectLocalization(NameKey + "_Desc", desc);
            LocalizationHelper.InjectLocalization("Item_" + TypeId, name);
            LocalizationHelper.InjectLocalization("Item_" + TypeId + "_Desc", desc);
            LocalizationHelper.InjectLocalization("Tag_" + DeagleTag, L10n.T("沙漠之鹰专用", "Desert Eagle Only"));
            DeagleSpinQuest.InjectLocalizations();
        }
    }
}
