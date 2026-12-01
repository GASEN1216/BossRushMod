using System;
using System.Collections.Generic;
using BossRush;

internal static partial class Program
{
    private static void SetTests()
    {
        SetTypeIdSetsMatchLegacy();
        SetDragonMatchesLegacy();
        SetBestiaryPairs();
        SetStatTable();
    }

    /// <summary>冰霜、雷霆：在旧常量附近与百兽志段里穷举头甲组合，新判式与旧判式逐个相同。</summary>
    private static void SetTypeIdSetsMatchLegacy()
    {
        var ids = new List<int> { 0, -1, 500052, 500053, 500054, 500055, 500056, 500057, BestiaryItemIds.First, BestiaryItemIds.Last };
        for (int b = 0; b < BestiaryItemIds.BiomeCount; b++) ids.Add(BestiaryItemIds.Gear(b, 0, false));
        int matches = 0;
        foreach (int helmet in ids)
            foreach (int armor in ids)
            {
                Eq(LegacySets.FrostSet(helmet, armor), GearSetRegistry.IsWorn(GearSetRegistry.Frost, helmet, armor), "冰霜 " + helmet + "/" + armor);
                Eq(LegacySets.ThunderSet(helmet, armor), GearSetRegistry.IsWorn(GearSetRegistry.Thunder, helmet, armor), "雷霆 " + helmet + "/" + armor);
                if (LegacySets.FrostSet(helmet, armor) || LegacySets.ThunderSet(helmet, armor)) matches++;
            }
        Eq(2, matches, "穷举里恰好两组成套（探针没失明）");
        Check(!GearSetRegistry.IsWorn("unknown", 500053, 500054), "不认识的套装 id 不成套");
        Check(!GearSetRegistry.IsWorn(GearSetRegistry.Dragon, 500053, 500054), "龙套不按 TypeID 认");
    }

    /// <summary>龙套、龙王套：名字片段的穷举（null、空、单片段、两片段同串、只在 DisplayName 里、英文名），头甲各自与旧 if / else-if 相同。</summary>
    private static void SetDragonMatchesLegacy()
    {
        string[] names =
        {
            null, "", "龙头", "龙甲", "龙王之冕", "龙王鳞铠", "龙王之冕·龙头", "龙头龙王之冕", "龙甲与龙王鳞铠", "赤龙头盔", "龙王", "龙", "Dragon Helm",
            "BossRush_DragonHelm", "龍頭", "龙王鳞", "冕",
        };
        int helmHits = 0, kingHelmHits = 0, armorHits = 0, kingArmorHits = 0;
        foreach (string raw in names)
            foreach (string display in names)
            {
                int legacyHelm = LegacySets.Helm(raw, display), legacyArmor = LegacySets.Armor(raw, display);
                Eq(legacyHelm, GearSetRegistry.DragonHelmKind(raw, display), "龙头判式 [" + raw + "|" + display + "]");
                Eq(legacyArmor, GearSetRegistry.DragonArmorKind(raw, display), "龙甲判式 [" + raw + "|" + display + "]");
                if (legacyHelm == 1) helmHits++;
                if (legacyHelm == 2) kingHelmHits++;
                if (legacyArmor == 1) armorHits++;
                if (legacyArmor == 2) kingArmorHits++;
            }
        Check(helmHits > 0 && kingHelmHits > 0 && armorHits > 0 && kingArmorHits > 0, "四种结果都穷举到了");
        // 成套式：新代码沿用旧的 hasFull*Set 两行，这里把头甲种类的 9 种组合与旧式比一遍。
        for (int helm = 0; helm < 3; helm++)
            for (int armor = 0; armor < 3; armor++)
            {
                bool active, king;
                LegacySets.Dragon(helm, armor, out active, out king);
                Eq(helm == armor && helm != 0, active, "龙套成套 " + helm + "/" + armor);
                Eq(helm == 2 && armor == 2, king, "龙王套 " + helm + "/" + armor);
            }
    }

    /// <summary>百兽志 18 套：头甲同群系、同为本体或同为岚染才成套；混穿、跨群系、拿武器当甲都不成套。</summary>
    private static void SetBestiaryPairs()
    {
        var gear = new List<int>();
        for (int id = BestiaryItemIds.EquipmentFirst; id < BestiaryItemIds.BlueprintFirst; id++) gear.Add(id);
        gear.Add(500053);
        gear.Add(0);
        var seen = new HashSet<int>();
        foreach (int helmet in gear)
            foreach (int armor in gear)
            {
                int set = GearSetRegistry.BestiarySetOf(helmet, armor);
                bool expected = BestiaryItemIds.Contains(helmet) && BestiaryItemIds.Contains(armor)
                    && BestiaryItemCatalog.GearSlotOf(helmet) == BestiaryItemIds.GearHead
                    && BestiaryItemCatalog.GearSlotOf(armor) == BestiaryItemIds.GearArmor
                    && BestiaryItemCatalog.BiomeOf(helmet) == BestiaryItemCatalog.BiomeOf(armor)
                    && BestiaryItemCatalog.IsStormGear(helmet) == BestiaryItemCatalog.IsStormGear(armor);
                if (!expected)
                {
                    Eq(-1, set, "不成套 " + helmet + "/" + armor);
                    continue;
                }
                int want = BestiaryItemCatalog.BiomeOf(helmet) + (BestiaryItemCatalog.IsStormGear(helmet) ? 9 : 0);
                Eq(want, set, "套装下标 " + helmet + "/" + armor);
                Check(seen.Add(set), "每套只有一组头甲");
            }
        Eq(GearSetRegistry.BestiarySetCount, seen.Count, "18 套都穷举到");
        Eq(-1, GearSetRegistry.BestiarySetOf(500053, 500054), "冰霜套不是百兽志套");
    }

    private static void SetStatTable()
    {
        int n = GearSetRegistry.SetStatBiome.Length;
        Eq(n, GearSetRegistry.SetStatKey.Length, "套装属性表等长 key");
        Eq(n, GearSetRegistry.SetStatValue.Length, "套装属性表等长 value");
        Eq(n, GearSetRegistry.SetStatPercent.Length, "套装属性表等长 percent");
        for (int i = 0; i < n; i++)
        {
            Check(GearSetRegistry.SetStatBiome[i] >= 0 && GearSetRegistry.SetStatBiome[i] < BestiaryItemIds.BiomeCount, "属性行群系合法 " + i);
            Check(!string.IsNullOrEmpty(GearSetRegistry.SetStatKey[i]) && GearSetRegistry.SetStatValue[i] != 0f, "属性行有键有值 " + i);
            if (GearSetRegistry.SetStatKey[i].StartsWith("ElementFactor_", StringComparison.Ordinal))
                Check(GearSetRegistry.SetStatValue[i] < 0f, "元素系数是减伤（负值）" + i);
        }
        Check(GearSetRegistry.StormSetStatValue < 0f, "岚染加的电系效果是减伤");
    }
}
