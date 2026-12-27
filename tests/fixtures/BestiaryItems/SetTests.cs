using System;
using System.Collections.Generic;
using BossRush;

internal static partial class Program
{
    private static void SetTests()
    {
        SetTypeIdSetsMatchLegacy();
        SetDragonPairs();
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
    }

    /// <summary>
    /// 龙裔（赤龙首 + 焰鳞甲）、龙皇（龙皇之冕 + 龙皇鳞铠）：和相邻编号、别的套装穷举头甲组合，只有自己那一对成套；
    /// 两套混穿、头甲穿反都不成套。编号写死在这里，不取生产常量。判据的入参只有编号，所以显示名和语言碰不到结果。
    /// </summary>
    private static void SetDragonPairs()
    {
        const int helm = 500003, armor = 500004, crown = 500011, mail = 500012;
        int[] ids = { 0, -1, 500002, helm, armor, 500005, 500010, crown, mail, 500013, 500053, 500054, 500055, 500056, BestiaryItemIds.First };
        int dragon = 0, king = 0;
        foreach (int h in ids)
            foreach (int a in ids)
            {
                bool wornDragon = GearSetRegistry.IsWorn(GearSetRegistry.Dragon, h, a), wornKing = GearSetRegistry.IsWorn(GearSetRegistry.DragonKing, h, a);
                Eq(h == helm && a == armor, wornDragon, "龙裔套 " + h + "/" + a);
                Eq(h == crown && a == mail, wornKing, "龙皇套 " + h + "/" + a);
                if (wornDragon) dragon++;
                if (wornKing) king++;
            }
        Eq(1, dragon, "龙裔套恰好一对成套（探针没失明）");
        Eq(1, king, "龙皇套恰好一对成套（探针没失明）");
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
