// ============================================================================
// DeagleSpinConfig.cs - 沙鹰刺客模组：沙漠之鹰转枪模组（500521）的编号、数值与文案
// ============================================================================
// 捐赠者「卢敖」的构想：腰射更稳、换弹更快、弹匣固定一发、射程与爆头更强，换弹时枪在掌心转一圈。
// 只能装进沙漠之鹰（官方 785）的特殊槽；官方沙鹰没有这个槽，由 DeagleSpinItem 补上。
// 数值口径（捐赠者提、owner 2026-12-24 定）：没重铸、没天赋时一枪头过 100，当狙用；整件可以重铸，不锁条目。
//   伤害不动（28.5），暴击倍率 1.6 → 4.0，无甲爆头 114；模组洗到最差 80，枪和模组都洗满 257。
//   换弹 3.0 → 1.8 秒，洗满正好 1.2 秒；枪也洗满是 0.6 秒，转枪还看得清，每秒爆头约 383，低于洗满的 AK-47（约 450）。
//   换弹、枪声、开镜都用 PercentageMultiply：和快速弹匣、消音器、重铸相乘，不会相加到 0 以下。
//   枪声 32.4 → 16.2 米；官方手枪消音器是 −75%，相加会变成完全没声，相乘是 4 米。官方判定低于原值 95% 就播消音的开枪声。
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
        internal const float ItemWeight = 0f;

        internal const float CritFactorAdd = 2.4f;
        internal const float ReloadTimeMultiply = -0.4f;
        internal const float BulletDistanceAdd = 8f;
        internal const float DamageOverDistanceAdd = 0.5f;
        internal const float HipScatterPercent = -0.5f;
        internal const float ArmorPiercingAdd = 1f;
        internal const float SoundRangeMultiply = -0.5f;
        internal const float AdsTimeMultiply = -0.3f;
        internal const int FixedCapacity = 1;
        /// <summary>大于官方三种修正的默认顺序（0 / 100 / 200），保证最后算。</summary>
        internal const int CapacityZeroOrder = 1000;
        internal const int CapacityFixOrder = 1001;

        internal const string DisplayNameCN = "沙鹰刺客模组";
        internal const string DisplayNameEN = "Desert Eagle Assassin Module";

        internal static string DisplayName { get { return L10n.T(DisplayNameCN, DisplayNameEN); } }

        internal static string DescriptionCN
        {
            get { return DonorItems.WithTagCN("特制机匣和枪身系统大幅提高了对头部伤害和穿甲能力，代价是弹匣只能容纳一发子弹。打完在掌心转一圈，下一发就上了膛。"); }
        }

        internal static string DescriptionEN
        {
            get { return DonorItems.WithTagEN("A custom receiver and frame greatly boost headshot damage and armor piercing, at the cost of a magazine that holds a single round. Fire, spin it once round your palm, and the next round is in."); }
        }

        internal static string Description { get { return L10n.T(DescriptionCN, DescriptionEN); } }

        /// <summary>装上模组后的全部修正。target 都是 Parent：只改插着它的那把枪。</summary>
        internal static ModifierDescription[] BuildModifiers()
        {
            return new[]
            {
                new ModifierDescription(ModifierTarget.Parent, "CritDamageFactor", ModifierType.Add, CritFactorAdd),
                new ModifierDescription(ModifierTarget.Parent, "ReloadTime", ModifierType.PercentageMultiply, ReloadTimeMultiply),
                new ModifierDescription(ModifierTarget.Parent, "BulletDistance", ModifierType.Add, BulletDistanceAdd),
                new ModifierDescription(ModifierTarget.Parent, "DmgOverDistance", ModifierType.Add, DamageOverDistanceAdd),
                new ModifierDescription(ModifierTarget.Parent, "ScatterFactor", ModifierType.PercentageAdd, HipScatterPercent),
                new ModifierDescription(ModifierTarget.Parent, "ArmorPiercing", ModifierType.Add, ArmorPiercingAdd),
                new ModifierDescription(ModifierTarget.Parent, "SoundRange", ModifierType.PercentageMultiply, SoundRangeMultiply),
                new ModifierDescription(ModifierTarget.Parent, "ADSTime", ModifierType.PercentageMultiply, AdsTimeMultiply),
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
