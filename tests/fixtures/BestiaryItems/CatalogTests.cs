using System;
using System.Collections.Generic;
using BossRush;

internal static partial class Program
{
    // 名册 3.1 的价值表（1–5 档），这里独立抄一份，和生产表比，不从生产读期望。
    private static readonly int[] RosterCommon = { 120, 180, 260, 380, 520 };
    private static readonly int[] RosterSeasonal = { 240, 360, 520, 760, 1040 };
    private static readonly int[] RosterRare = { 960, 1440, 2080, 3040, 4160 };
    private static readonly int[] RosterCore = { 2400, 3600, 5200, 7600, 10400 };
    private static readonly int[] RosterStormMaterial = { 480, 720, 1040, 1520, 2080 };
    private static readonly int[] RosterBiomeConsumable = { 300, 400, 500, 650, 800 };
    private static readonly int[] RosterArmorPiece = { 6000, 9000, 13000, 19000, 26000 };
    private static readonly int[] RosterWeapon = { 9000, 13500, 19500, 28500, 39000 };
    // 名册 2.3 的装备数值（1–5 档）。
    private static readonly int[] RosterArmorLevel = { 2, 3, 4, 5, 6 };
    private static readonly int[] RosterDps = { 70, 90, 105, 120, 130 };
    private static readonly int[] RosterDurability = { 100, 100, 150, 220, 300 };
    private const int StormDps = 190;
    private static readonly int[] RosterStormDurability = { 175, 260, 375, 550, 750 };
    // 名册 2.1：群系档位（零号区 1、仓库区 2、末班编组站 2、农场镇 3、潮闸镇 3、J-Lab 4、37 号 4、风暴区 5、天空岛 5）。
    private static readonly int[] RosterTier = { 1, 2, 2, 3, 3, 4, 4, 5, 5 };

    private static void CatalogTests()
    {
        string error;
        Check(BestiaryItemIds.Validate(out error), "物品号表自洽: " + error);
        Eq<string>(null, BestiaryItemCatalog.Validate(), "目录表长、类别、品质、堆叠、文本齐全");
        Eq(225, BestiaryItemIds.Count, "225 件");
        Eq(46, BestiaryItemIds.MaterialCount, "材料 46");
        Eq(14, BestiaryItemIds.ConsumableCount, "消耗品 14");
        Eq(54, BestiaryItemIds.EquipmentCount, "装备 54");
        Eq(18, BestiaryItemIds.BlueprintCount, "蓝图 18");
        Eq(89, BestiaryItemIds.BannerCount, "旗帜 89");
        Eq(4, BestiaryItemIds.CritterCount, "小动物相关 4");

        CatalogKinds();
        CatalogValuesAndQuality();
        CatalogGearStats();
        CatalogTexts();
    }

    private static void CatalogKinds()
    {
        var counts = new Dictionary<BestiaryItemKind, int>();
        for (int id = BestiaryItemIds.First; id <= BestiaryItemIds.Last; id++)
        {
            BestiaryItemKind kind = BestiaryItemCatalog.KindOf(id);
            int n;
            counts.TryGetValue(kind, out n);
            counts[kind] = n + 1;
        }
        Eq(36, counts[BestiaryItemKind.Material], "群系材料 36");
        Eq(9, counts[BestiaryItemKind.StormMaterial], "岚染材料 9");
        Eq(1, counts[BestiaryItemKind.StormCrystal], "岚晶 1");
        Eq(14, counts[BestiaryItemKind.Consumable], "消耗品 14");
        Eq(54, counts[BestiaryItemKind.Gear], "装备 54");
        Eq(18, counts[BestiaryItemKind.Blueprint], "蓝图 18");
        Eq(89, counts[BestiaryItemKind.Banner], "旗帜 89");
        Eq(4, counts[BestiaryItemKind.Critter], "小动物相关 4");
        Eq(BestiaryItemKind.None, BestiaryItemCatalog.KindOf(BestiaryItemIds.First - 1), "段前不归类");
        Eq(BestiaryItemKind.None, BestiaryItemCatalog.KindOf(BestiaryItemIds.Last + 1), "段后不归类");

        for (int b = 0; b < BestiaryItemIds.BiomeCount; b++)
        {
            Eq(RosterTier[b], BestiaryItemCatalog.TierOf(BestiaryItemIds.Material(b, BestiaryItemIds.MaterialCommon)), "群系档位 " + b);
            for (int k = 0; k <= BestiaryItemIds.MaterialLairCore; k++)
            {
                int id = BestiaryItemIds.Material(b, k);
                Eq(b, BestiaryItemCatalog.BiomeOf(id), "材料群系 " + id);
                Eq(k, BestiaryItemCatalog.MaterialKindOf(id), "材料种类 " + id);
            }
            Eq(b, BestiaryItemCatalog.BiomeOf(BestiaryItemIds.StormMaterial(b)), "岚染材料群系 " + b);
            Eq(b, BestiaryItemCatalog.BiomeOf(BestiaryItemIds.ConsumableFirst + b), "群系消耗品 " + b);
            for (int slot = 0; slot < 3; slot++)
            {
                int gear = BestiaryItemIds.Gear(b, slot, false), storm = BestiaryItemIds.Gear(b, slot, true);
                Eq(slot, BestiaryItemCatalog.GearSlotOf(gear), "装备槽 " + gear);
                Eq(slot, BestiaryItemCatalog.GearSlotOf(storm), "岚染装备槽 " + storm);
                Check(!BestiaryItemCatalog.IsStormGear(gear) && BestiaryItemCatalog.IsStormGear(storm), "岚染判定 " + gear);
                Eq(gear, BestiaryItemCatalog.BaseOfStormVariant(storm), "岚染版的本体 " + storm);
                Eq(b, BestiaryItemCatalog.BiomeOf(storm), "岚染装备群系 " + storm);
            }
            int bp = BestiaryItemIds.Blueprint(b, false), sbp = BestiaryItemIds.Blueprint(b, true);
            Check(!BestiaryItemCatalog.IsStormBlueprint(bp) && BestiaryItemCatalog.IsStormBlueprint(sbp), "岚化蓝图判定 " + b);
            Eq(bp, BestiaryItemCatalog.BaseOfStormVariant(sbp), "岚化蓝图的本体 " + b);
            Eq(b, BestiaryItemCatalog.BiomeOf(sbp), "岚化蓝图群系 " + b);
        }
        for (int i = 9; i < BestiaryItemIds.ConsumableCount; i++)
            Eq(-1, BestiaryItemCatalog.BiomeOf(BestiaryItemIds.ConsumableFirst + i), "跨群系消耗品没有群系 " + i);
        Eq(-1, BestiaryItemCatalog.BiomeOf(BestiaryItemIds.StormCrystal), "岚晶没有群系");
    }

    private static void CatalogValuesAndQuality()
    {
        for (int b = 0; b < BestiaryItemIds.BiomeCount; b++)
        {
            int t = RosterTier[b] - 1;
            Eq(RosterCommon[t], BestiaryItemCatalog.ValueOf(BestiaryItemIds.Material(b, 0)), "普通材料价值 " + b);
            Eq(RosterSeasonal[t], BestiaryItemCatalog.ValueOf(BestiaryItemIds.Material(b, 1)), "时令材料价值 " + b);
            Eq(RosterRare[t], BestiaryItemCatalog.ValueOf(BestiaryItemIds.Material(b, 2)), "稀有材料价值 " + b);
            Eq(RosterCore[t], BestiaryItemCatalog.ValueOf(BestiaryItemIds.Material(b, 3)), "巢穴核价值 " + b);
            Eq(RosterStormMaterial[t], BestiaryItemCatalog.ValueOf(BestiaryItemIds.StormMaterial(b)), "岚染材料价值 " + b);
            Eq(RosterBiomeConsumable[t], BestiaryItemCatalog.ValueOf(BestiaryItemIds.ConsumableFirst + b), "群系消耗品价值 " + b);
            Eq(2, BestiaryItemCatalog.QualityOf(BestiaryItemIds.Material(b, 0)), "普通材料品质 2");
            Eq(3, BestiaryItemCatalog.QualityOf(BestiaryItemIds.Material(b, 1)), "时令材料品质 3");
            Eq(4, BestiaryItemCatalog.QualityOf(BestiaryItemIds.Material(b, 2)), "稀有材料品质 4");
            Eq(5, BestiaryItemCatalog.QualityOf(BestiaryItemIds.Material(b, 3)), "巢穴核品质 5");
            Eq(4, BestiaryItemCatalog.QualityOf(BestiaryItemIds.StormMaterial(b)), "岚染材料品质 4");
            Eq(2, BestiaryItemCatalog.QualityOf(BestiaryItemIds.ConsumableFirst + b), "群系消耗品品质 2");
            for (int slot = 0; slot < 3; slot++)
            {
                int gear = BestiaryItemIds.Gear(b, slot, false), storm = BestiaryItemIds.Gear(b, slot, true);
                int expected = slot == BestiaryItemIds.GearWeapon ? RosterWeapon[t] : RosterArmorPiece[t];
                Eq(expected, BestiaryItemCatalog.ValueOf(gear), "装备价值 " + gear);
                Eq((int)(expected * 2.5f), BestiaryItemCatalog.ValueOf(storm), "岚染版价值 = 原件 × 2.5 " + storm);
                int q = BestiaryItemCatalog.QualityOf(gear);
                Check(q >= 3 && q <= 5, "装备品质 3–5: " + gear + " → " + q);
                Eq(6, BestiaryItemCatalog.QualityOf(storm), "岚染版品质 6 " + storm);
            }
        }
        Eq(800, BestiaryItemCatalog.ValueOf(BestiaryItemIds.StormCrystal), "岚晶 800");
        Eq(4, BestiaryItemCatalog.QualityOf(BestiaryItemIds.StormCrystal), "岚晶品质 4");
        Eq(1500, BestiaryItemCatalog.ValueOf(BestiaryItemIds.Lure), "诱饵 1500");
        Eq(600, BestiaryItemCatalog.ValueOf(BestiaryItemIds.RepellentSmoke), "驱兽烟 600");
        Eq(4000, BestiaryItemCatalog.ValueOf(BestiaryItemIds.LairToken), "巢穴信物 4000");
        Eq(500, BestiaryItemCatalog.ValueOf(BestiaryItemIds.InsulatingPatch), "绝缘贴 500");
        Eq(6000, BestiaryItemCatalog.ValueOf(BestiaryItemIds.BeastTideHorn), "兽潮号角 6000");
        Eq(60, BestiaryItemCatalog.ValueOf(BestiaryItemIds.RawMeat), "生肉 60");
        Eq(150, BestiaryItemCatalog.ValueOf(BestiaryItemIds.RoastedMeat), "烤肉 150");
        Eq(8000, BestiaryItemCatalog.ValueOf(BestiaryItemIds.GoldenFluff), "金毛团 8000");
        for (int i = 0; i < BestiaryItemIds.BannerCount; i++)
            Eq(500, BestiaryItemCatalog.ValueOf(BestiaryItemIds.BannerFirst + i), "旗帜 500");

        // 不能卖：蓝图与冠菌蚓，其余都能卖。
        for (int id = BestiaryItemIds.First; id <= BestiaryItemIds.Last; id++)
        {
            bool expected = BestiaryItemCatalog.KindOf(id) == BestiaryItemKind.Blueprint || id == BestiaryItemIds.CrowncapWorm;
            Eq(expected, BestiaryItemCatalog.IsNotSellable(id), "不能卖 " + id);
            Check(BestiaryItemCatalog.MaxStackOf(id) >= 1, "堆叠至少 1: " + id);
            Check(BestiaryItemCatalog.WeightOf(id) > 0f, "有重量: " + id);
            if (BestiaryItemCatalog.KindOf(id) == BestiaryItemKind.Gear || BestiaryItemCatalog.KindOf(id) == BestiaryItemKind.Blueprint
                || BestiaryItemCatalog.KindOf(id) == BestiaryItemKind.Banner || id == BestiaryItemIds.CrowncapWorm)
                Eq(1, BestiaryItemCatalog.MaxStackOf(id), "装备、蓝图、旗帜、冠菌蚓不堆叠: " + id);
        }
    }

    private static void CatalogGearStats()
    {
        for (int b = 0; b < BestiaryItemIds.BiomeCount; b++)
        {
            int t = RosterTier[b] - 1;
            for (int slot = 0; slot < 3; slot++)
            {
                int gear = BestiaryItemIds.Gear(b, slot, false), storm = BestiaryItemIds.Gear(b, slot, true);
                if (slot == BestiaryItemIds.GearWeapon)
                {
                    Eq(0, BestiaryItemCatalog.ArmorLevelOf(gear), "武器没有护甲等级");
                    Eq(RosterDps[t], BestiaryItemCatalog.WeaponSustainedDpsOf(gear), "武器持续秒伤 " + gear);
                    Eq(StormDps, BestiaryItemCatalog.WeaponSustainedDpsOf(storm), "岚染武器持续秒伤 " + storm);
                    Eq((float)RosterDurability[t], BestiaryItemCatalog.MaxDurabilityOf(gear), "武器满耐久 " + gear);
                    Eq((float)RosterStormDurability[t], BestiaryItemCatalog.MaxDurabilityOf(storm), "岚染武器满耐久 " + storm);
                    Check(BestiaryItemCatalog.WeaponSustainedDpsOf(gear) <= 132, "翻转前不超过官方最好的枪 132: " + gear);
                    WeaponDamageAfterPelletSplit(gear, RosterDps[t]);
                    WeaponDamageAfterPelletSplit(storm, StormDps);
                }
                else
                {
                    Eq(RosterArmorLevel[t], BestiaryItemCatalog.ArmorLevelOf(gear), "护甲等级 " + gear);
                    Eq(7, BestiaryItemCatalog.ArmorLevelOf(storm), "岚染版头甲 7 级 " + storm);
                    Eq(0, BestiaryItemCatalog.WeaponSustainedDpsOf(gear), "头甲没有秒伤");
                    Check(BestiaryItemCatalog.MaxDurabilityOf(gear) > 0f && BestiaryItemCatalog.MaxDurabilityOf(storm) > 0f, "头甲有耐久 " + gear);
                }
            }
        }
        Eq(0f, BestiaryItemCatalog.MaxDurabilityOf(BestiaryItemIds.StormCrystal), "非装备没有耐久");
        Eq(0f, BestiaryItemCatalog.WeaponDamageOf(BestiaryItemIds.Gear(0, BestiaryItemIds.GearHead, false)), "头没有每发伤害");
        Eq(0f, BestiaryItemCatalog.DamagePerShotFor(100f, 0f, 10, 1f), "射速 0 非法");
        Eq(0f, BestiaryItemCatalog.DamagePerShotFor(100f, 1f, 0, 1f), "弹匣 0 非法");
    }

    /// <summary>按官方 ShootOneBullet 分摊 Damage 后，全中一匣再换弹仍要达到目标秒伤。</summary>
    private static void WeaponDamageAfterPelletSplit(int weapon, int expectedDps)
    {
        int biome = BestiaryItemCatalog.BiomeOf(weapon);
        float damage = BestiaryItemCatalog.WeaponDamageOf(weapon);
        Check(damage > 0f, "每发伤害为正 " + weapon);
        float rate = BestiaryItemCatalog.WeaponFireRate[biome];
        float dps = damage * rate;
        if (!BestiaryItemCatalog.IsMeleeWeapon(biome))
        {
            int pellets = BestiaryItemCatalog.WeaponProjectiles[biome];
            int capacity = BestiaryItemCatalog.WeaponCapacity[biome];
            float damagePerPellet = damage / pellets;
            float magazineDamage = damagePerPellet * capacity * pellets;
            dps = magazineDamage / (capacity / rate + BestiaryItemCatalog.WeaponReload[biome]);
        }
        if (biome == 5 && BestiaryItemCatalog.IsStormGear(weapon))
        {
            Check(dps < 176f && dps > 175f, "岚染注射枪首次命中不可提前吃标记 " + dps);
            dps *= 1.08f;
        }
        Check(Math.Abs(dps - expectedDps) < 0.01f, "官方分摊后的持续秒伤 " + weapon + ": " + dps + " vs " + expectedDps);
    }

    private static void CatalogTexts()
    {
        var cnNames = new HashSet<string>(StringComparer.Ordinal);
        var enNames = new HashSet<string>(StringComparer.Ordinal);
        var icons = new HashSet<string>(StringComparer.Ordinal);
        for (int id = BestiaryItemIds.First; id <= BestiaryItemIds.Last; id++)
        {
            string cn = BestiaryItemCatalog.Text(id, 0), en = BestiaryItemCatalog.Text(id, 1);
            string cnDesc = BestiaryItemCatalog.Text(id, 2), enDesc = BestiaryItemCatalog.Text(id, 3);
            foreach (string text in new[] { cn, en, cnDesc, enDesc })
            {
                Check(!string.IsNullOrEmpty(text), "文本齐全 " + id);
                Check(text.IndexOf("BossRush_", StringComparison.Ordinal) < 0, "文本不是原始键 " + id + ": " + text);
                Check(text.IndexOf('*') < 0, "文本不带星号 " + id);
            }
            Check(HasCjk(cn) && HasCjk(cnDesc), "中文名与说明有中文 " + id + ": " + cn);
            Check(!HasCjk(en) && !HasCjk(enDesc), "英文名与说明没有中文 " + id + ": " + en);
            Check(cnNames.Add(cn), "中文名不重复: " + cn);
            Check(enNames.Add(en), "英文名不重复: " + en);
            string icon = BestiaryItemCatalog.IconName(id);
            Check(!string.IsNullOrEmpty(icon) && icon.StartsWith("bestiary_", StringComparison.Ordinal), "图标名带 bestiary_ 前缀 " + id + ": " + icon);
            Check(icons.Add(icon), "图标名不重复: " + icon);
            Check(BestiaryItemIds.NameKey(id).StartsWith(BestiaryItemIds.KeyPrefix, StringComparison.Ordinal), "名字键前缀 " + id);
        }
        Eq<string>(null, BestiaryItemCatalog.Text(BestiaryItemIds.Last + 1, 0), "段外没有文本");
        Eq<string>(null, BestiaryItemCatalog.IconName(BestiaryItemIds.First - 1), "段外没有图标");
        for (int variant = 0; variant < 2; variant++)
        {
            int launcher = BestiaryItemIds.Gear(BestiaryItemIds.BiomeIndex("si"), BestiaryItemIds.GearWeapon, variant == 1);
            Check(BestiaryItemCatalog.Text(launcher, 2).Contains("命中敌人")
                && BestiaryItemCatalog.Text(launcher, 3).Contains("Hits on enemies"), "浮石投掷器两种语言都说明须直接命中敌人 " + launcher);
        }
        // 岚染版名字前加「岚染 · 」（名册 2.3）；岚化蓝图名字以「岚化 · 」开头（名册 2.4）。
        for (int b = 0; b < BestiaryItemIds.BiomeCount; b++)
        {
            for (int slot = 0; slot < 3; slot++)
            {
                string baseName = BestiaryItemCatalog.Text(BestiaryItemIds.Gear(b, slot, false), 0);
                Eq("岚染 · " + baseName, BestiaryItemCatalog.Text(BestiaryItemIds.Gear(b, slot, true), 0), "岚染版中文名");
            }
            Check(BestiaryItemCatalog.Text(BestiaryItemIds.Blueprint(b, true), 0).StartsWith("岚化 · ", StringComparison.Ordinal), "岚化蓝图中文名 " + b);
        }
    }

    private static bool HasCjk(string text)
    {
        foreach (char c in text) if (c >= 0x4E00 && c <= 0x9FFF) return true;
        return false;
    }
}
