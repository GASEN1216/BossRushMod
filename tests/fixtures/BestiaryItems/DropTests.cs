using System;
using System.Collections.Generic;
using BossRush;

internal static partial class Program
{
    // 档 1 / 3 / 5 取零号区、农场镇、风暴区（名册 3.6 的口径）。
    private static readonly int[] TierBiomes = { 0, 3, 7 };
    private const int BestiaryRules_LairSlot = (int)BestiarySlot.Lair;

    private static void DropTests()
    {
        DropSourcesFollowFamilies();
        DropFixedOutcomes();
        DropBlueprintStates();
        DropExpectationsMatchRoster();
        DropStormedBossCrystals();
        DropObservedRange();
        DropFinishGear();
        DropSlingshot();
    }

    /// <summary>岚化巢穴主打死后正好掉一件本图岚染装备，最后打的那一面占六成；别的来源都不掉。</summary>
    private static void DropFinishGear()
    {
        for (int b = 0; b < BestiaryItemIds.BiomeCount; b++)
            for (int favored = 0; favored < 3; favored++)
            {
                var c = Ctx(BestiaryDropSource.StormLair, b); c.AfterFlip = true; c.FavoredGear = 1 << favored;
                var got = new int[3];
                for (int i = 0; i < 100; i++)
                {
                    int id = BestiaryDropRules.FinishGear(c, (i + 0.5f) / 100f), slot = BestiaryItemCatalog.GearSlotOf(id);
                    Check(slot >= 0 && slot < 3 && id == BestiaryItemIds.Gear(b, slot, true), "掉的是本图岚染装备 " + id);
                    got[slot]++;
                }
                for (int slot = 0; slot < 3; slot++) Eq(slot == favored ? 60 : 20, got[slot], "群系 " + b + " 偏向 " + favored + " 槽 " + slot);
                List<BestiaryDrop> seen = RollWith(c, 0f, 0f);
                Eq("storm_gear=0", BestiaryDropRules.CheckObserved(c, seen), "少了那一件要认得出来");
                BestiaryDropRules.Add(seen, BestiaryDropRules.FinishGear(c, 0.5f), 1);
                Eq(null, BestiaryDropRules.CheckObserved(c, seen), "正好一件合规");
                BestiaryDropRules.Add(seen, BestiaryItemIds.Gear(b, favored, true), 1);
                Eq("storm_gear=2", BestiaryDropRules.CheckObserved(c, seen), "多一件要认得出来");
            }
        foreach (BestiaryDropSource source in (BestiaryDropSource[])Enum.GetValues(typeof(BestiaryDropSource)))
            if (source != BestiaryDropSource.StormLair) Eq(0, BestiaryDropRules.FinishGear(Ctx(source, 0), 0.5f), source + " 不掉岚染装备");
    }

    /// <summary>弹弓（500448）只从弹弓顽童偶尔掉，带一叠官方木矢；别的家族、roll 不中都不掉。</summary>
    private static void DropSlingshot()
    {
        Check(BestiaryDropRules.SlingshotChance > 0f && BestiaryDropRules.SlingshotChance <= 0.15f, "弹弓是偶尔掉");
        Check(BestiaryDropRules.DropsSlingshot("gz_slingshot_brat", 0f), "弹弓顽童 roll 中了掉弹弓");
        Check(!BestiaryDropRules.DropsSlingshot("gz_slingshot_brat", BestiaryDropRules.SlingshotChance), "roll 不中不掉");
        Check(!BestiaryDropRules.DropsSlingshot("gz_scav_duckling", 0f), "别的家族不掉弹弓");
        Check(!BestiaryDropRules.DropsSlingshot(null, 0f), "没有家族不掉弹弓");
        Check(BestiaryDropRules.WoodArrowTypeId == 648 && BestiaryDropRules.SlingshotArrows > 0, "附带官方木矢");
        BestiaryWeaponSpec spec;
        Check(BestiaryWeaponRules.TryGet(BossRushItemIds.Slingshot, out spec) && spec.Mod && spec.Ammo == BestiaryDropRules.WoodArrowTypeId,
            "敌人那把弹弓标 Mod（死后销毁），兜底弹就是掉的那种木矢");
        Check(!BestiaryItemIds.Contains(BossRushItemIds.Slingshot), "弹弓不在冻结的百兽志号段里");
    }

    /// <summary>F3 全自动拿地上实际掉的东西核范围：最少（全不中、不爆头）到最多（全中、爆头），范围外的物品算错。</summary>
    private static void DropObservedRange()
    {
        int b = 0;
        int common = BestiaryItemIds.Material(b, 0), seasonal = BestiaryItemIds.Material(b, 1), rare = BestiaryItemIds.Material(b, 2);
        BestiaryDropContext rareCtx = Ctx(BestiaryDropSource.Rare, b);
        Eq<string>(null, BestiaryDropRules.CheckObserved(rareCtx, new[] { new BestiaryDrop(rare, 1) }), "稀有掉 1 份合规");
        Check(BestiaryDropRules.CheckObserved(rareCtx, new BestiaryDrop[0]) != null, "稀有一件没掉不合规");
        Check(BestiaryDropRules.CheckObserved(rareCtx, new[] { new BestiaryDrop(rare, 2) }) != null, "稀有掉 2 份不合规（爆头不加）");
        Check(BestiaryDropRules.CheckObserved(rareCtx, new[] { new BestiaryDrop(rare, 1), new BestiaryDrop(common, 1) }) != null, "多出普通材料不合规");
        BestiaryDropContext commonCtx = Ctx(BestiaryDropSource.Common, b);
        Eq<string>(null, BestiaryDropRules.CheckObserved(commonCtx, new BestiaryDrop[0]), "普通没掷中合规");
        Eq<string>(null, BestiaryDropRules.CheckObserved(commonCtx, new[] { new BestiaryDrop(common, 2) }), "普通爆头 2 份合规");
        Check(BestiaryDropRules.CheckObserved(commonCtx, new[] { new BestiaryDrop(common, 3) }) != null, "普通 3 份不合规");
        Check(BestiaryDropRules.CheckObserved(commonCtx, new[] { new BestiaryDrop(seasonal, 1) }) != null, "普通家族掉时令不合规");
        BestiaryDropContext elite = Ctx(BestiaryDropSource.Elite, b);
        Eq<string>(null, BestiaryDropRules.CheckObserved(elite, new[] { new BestiaryDrop(common, 1), new BestiaryDrop(seasonal, 1), new BestiaryDrop(common, 1) }),
            "精英 2 + 1（分两叠捡到）合规");
        Check(BestiaryDropRules.CheckObserved(elite, new[] { new BestiaryDrop(common, 2) }) != null, "精英少了时令不合规");
        BestiaryDropContext flipped = Ctx(BestiaryDropSource.Common, b);
        flipped.AfterFlip = true;
        Eq<string>(null, BestiaryDropRules.CheckObserved(flipped, new BestiaryDrop[0]), "岚潮后没岚染的本体没掷中也合规");
        Check(BestiaryDropRules.CheckObserved(flipped, new[] { new BestiaryDrop(BestiaryItemIds.StormCrystal, 1) }) != null, "岚潮后没岚染的本体掉岚晶不合规");
        flipped.StormVariant = true;
        Check(BestiaryDropRules.CheckObserved(flipped, new BestiaryDrop[0]) != null, "岚染变种少了必掉的岚晶不合规");
        Eq<string>(null, BestiaryDropRules.CheckObserved(flipped, new[] { new BestiaryDrop(BestiaryItemIds.StormCrystal, 1) }), "岚染变种只有岚晶合规");
    }

    private static BestiaryDropContext Ctx(BestiaryDropSource source, int biome)
    {
        return new BestiaryDropContext { Source = source, Biome = biome };
    }

    /// <summary>按给定的掷骰序列掷一次；掷骰次数超过序列长度就报错（规则不能偷偷多掷）。</summary>
    private static List<BestiaryDrop> RollWith(BestiaryDropContext c, params float[] rolls)
    {
        int calls = 0;
        var output = new List<BestiaryDrop>();
        BestiaryDropRules.Roll(c, delegate
        {
            if (calls >= rolls.Length) throw new InvalidOperationException("多掷了一次: " + c.Source);
            return rolls[calls++];
        }, output);
        return output;
    }

    private static int CountOf(List<BestiaryDrop> drops, int typeId)
    {
        int n = 0;
        foreach (BestiaryDrop d in drops) if (d.TypeId == typeId) n += d.Count;
        return n;
    }

    private static int Total(List<BestiaryDrop> drops)
    {
        int n = 0;
        foreach (BestiaryDrop d in drops) n += d.Count;
        return n;
    }

    private static void DropSourcesFollowFamilies()
    {
        Eq(0, (int)BestiarySlot.Common, "槽位编号 Common");
        Eq(1, (int)BestiarySlot.Night, "槽位编号 Night");
        Eq(2, (int)BestiarySlot.Weather, "槽位编号 Weather");
        Eq(3, (int)BestiarySlot.Rare, "槽位编号 Rare");
        Eq(4, (int)BestiarySlot.Elite, "槽位编号 Elite");
        Eq(5, (int)BestiarySlot.Lair, "槽位编号 Lair");

        // 数据表里的家族：槽位决定掉法，id 前缀决定群系；同一个群系名只对应一个群系下标。
        var biomeIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        BestiaryCatalogData data = BestiaryCatalog.BuiltIn();
        Check(data.Families.Count >= 42, "数据表至少有六张官方图的 42 个家族");
        foreach (BestiaryFamily f in data.Families)
        {
            BestiaryDropSource expected;
            switch (f.Slot)
            {
                case BestiarySlot.Common: expected = BestiaryDropSource.Common; break;
                case BestiarySlot.Night: expected = BestiaryDropSource.Night; break;
                case BestiarySlot.Weather: expected = BestiaryDropSource.Weather; break;
                case BestiarySlot.Rare: expected = BestiaryDropSource.Rare; break;
                case BestiarySlot.Elite: expected = BestiaryDropSource.Elite; break;
                case BestiarySlot.Event: expected = BestiaryDropSource.None; break;
                default: expected = BestiaryDropSource.Lair; break;
            }
            if (f.Id == "all_scout_drone") expected = BestiaryDropSource.ScoutDrone;
            else if (f.Id == "all_windscar") expected = BestiaryDropSource.Windscar;
            else if (f.Id.IndexOf("_mimic", StringComparison.Ordinal) >= 0) expected = BestiaryDropSource.Mimic;
            else if (f.Id.IndexOf("_redmoon_", StringComparison.Ordinal) >= 0) expected = BestiaryDropSource.RedMoon;
            else if (f.Id.IndexOf("_lair_", StringComparison.Ordinal) >= 0)
                expected = f.Id.EndsWith("_storm", StringComparison.Ordinal) ? BestiaryDropSource.StormLair : BestiaryDropSource.Lair;
            Eq(expected, BestiaryDropRules.SourceOf((int)f.Slot, f.Id), "家族掉法 " + f.Id);
            Check(expected != BestiaryDropSource.None, "数据表里每个家族都有掉法（事件家族按 id 认）: " + f.Id);
            int biome = BestiaryDropRules.BiomeOfFamily(f.Id);
            // 全图共用的斥候无人机没有群系前缀，落地时按本趟群系（BestiaryDrops.ContextFor）。
            if (f.Biome == BestiaryCatalog.SharedBiome) { Eq(-1, biome, "全图共用的家族没有群系前缀: " + f.Id); continue; }
            Check(biome >= 0, "家族 id 前缀认得出群系: " + f.Id);
            int known;
            if (biomeIndex.TryGetValue(f.Biome, out known)) Eq(known, biome, "同一群系名对应同一群系下标: " + f.Id);
            else biomeIndex[f.Biome] = biome;
        }

        // 旗帜名单里的全部家族（含巢穴主、拟态、赤月夜、风痕、斥候）：名字认得出掉法，掉的材料在本群系。
        for (int i = 0; i < BestiaryItemIds.BannerCount; i++)
        {
            string family = BestiaryItemIds.Key(BestiaryItemIds.BannerFirst + i).Substring("Banner_".Length);
            BestiaryDropSource source = BestiaryDropRules.SourceOf(-1, family);
            int biome = BestiaryDropRules.BiomeOfFamily(family);
            if (family.StartsWith("all_", StringComparison.Ordinal))
            {
                Eq(-1, biome, "全图共用的家族没有群系: " + family);
                Check(source == BestiaryDropSource.Windscar || source == BestiaryDropSource.ScoutDrone, "风痕 / 斥候: " + family);
                continue;
            }
            Check(biome >= 0, "旗帜家族有群系: " + family);
            if (family.IndexOf("_lair_", StringComparison.Ordinal) >= 0) Eq(BestiaryDropSource.Lair, source, "巢穴主: " + family);
            else if (family.EndsWith("_mimic", StringComparison.Ordinal)) Eq(BestiaryDropSource.Mimic, source, "拟态: " + family);
            else if (family.IndexOf("_redmoon_", StringComparison.Ordinal) >= 0) Eq(BestiaryDropSource.RedMoon, source, "赤月夜: " + family);
            else Eq(BestiaryDropSource.None, source, "普通家族的掉法要靠槽位: " + family);
            if (family.IndexOf("_lair_", StringComparison.Ordinal) >= 0)
                Eq(BestiaryDropSource.StormLair, BestiaryDropRules.SourceOf(BestiaryRules_LairSlot, family + "_storm"), "岚化巢穴主带 _storm 后缀: " + family);
        }
        Eq(BestiaryDropSource.Windscar, BestiaryDropRules.SourceOf(4, "all_windscar"), "风痕不看槽位");
        Eq(BestiaryDropSource.None, BestiaryDropRules.SourceOf(9, "gz_unknown"), "未知槽位不掉");
        Eq(-1, BestiaryDropRules.BiomeOfFamily("x"), "太短的 id 没有群系");
        Eq(-1, BestiaryDropRules.BiomeOfFamily("zz_thing"), "不认识的前缀没有群系");
    }

    private static void DropFixedOutcomes()
    {
        for (int bi = 0; bi < TierBiomes.Length; bi++)
        {
            int b = TierBiomes[bi];
            int common = BestiaryItemIds.Material(b, 0), seasonal = BestiaryItemIds.Material(b, 1);
            int rare = BestiaryItemIds.Material(b, 2), core = BestiaryItemIds.Material(b, 3);

            // 普通 60%、时令 70%：掷中一份，爆头多一份；没掷中什么都不掉（翻转前）。
            Eq(1, CountOf(RollWith(Ctx(BestiaryDropSource.Common, b), 0.59f), common), "普通 60% 掷中");
            Eq(0, Total(RollWith(Ctx(BestiaryDropSource.Common, b), 0.61f)), "普通 60% 没掷中");
            var head = Ctx(BestiaryDropSource.Common, b); head.Headshot = true;
            Eq(2, CountOf(RollWith(head, 0f), common), "爆头多掉一份普通材料");
            Eq(1, CountOf(RollWith(Ctx(BestiaryDropSource.Night, b), 0.69f), seasonal), "夜行 70% 掷中");
            Eq(0, Total(RollWith(Ctx(BestiaryDropSource.Weather, b), 0.71f)), "天气 70% 没掷中");
            var headNight = Ctx(BestiaryDropSource.Night, b); headNight.Headshot = true;
            Eq(2, CountOf(RollWith(headNight, 0f), seasonal), "爆头多掉一份时令材料");

            // 稀有、拟态：必掉一份稀有材料，不掷骰，爆头不加。
            var rareHead = Ctx(BestiaryDropSource.Rare, b); rareHead.Headshot = true;
            Eq(1, CountOf(RollWith(rareHead), rare), "稀有必掉一份，爆头不加");
            var mimicHead = Ctx(BestiaryDropSource.Mimic, b); mimicHead.Headshot = true;
            Eq(1, CountOf(RollWith(mimicHead), rare), "拟态必掉一份稀有，爆头不加");

            // 精英：普通 2 + 时令 1，必掉；爆头只加在普通那份上。
            List<BestiaryDrop> elite = RollWith(Ctx(BestiaryDropSource.Elite, b));
            Eq(2, CountOf(elite, common), "精英普通 2");
            Eq(1, CountOf(elite, seasonal), "精英时令 1");
            var eliteHead = Ctx(BestiaryDropSource.Elite, b); eliteHead.Headshot = true;
            Eq(4, Total(RollWith(eliteHead)), "精英爆头多一份");

            // 赤月夜家族：时令一份必掉，爆头多一份。
            Eq(1, CountOf(RollWith(Ctx(BestiaryDropSource.RedMoon, b)), seasonal), "赤月夜时令必掉");
            var redHead = Ctx(BestiaryDropSource.RedMoon, b); redHead.Headshot = true;
            Eq(2, CountOf(RollWith(redHead), seasonal), "赤月夜爆头多一份");

            // 斥候无人机：本图稀有一份；岚潮后另加岚晶 1。
            Eq(1, Total(RollWith(Ctx(BestiaryDropSource.ScoutDrone, b))), "斥候翻转前只掉稀有");
            var scout = Ctx(BestiaryDropSource.ScoutDrone, b); scout.AfterFlip = true;
            Eq(1, CountOf(RollWith(scout), BestiaryItemIds.StormCrystal), "斥候岚潮后加岚晶");

            // 兽潮打完：巢穴核 1 + 普通 10 + 时令 5。
            List<BestiaryDrop> horde = RollWith(Ctx(BestiaryDropSource.HordeReward, b));
            Eq(1, CountOf(horde, core), "兽潮巢穴核 1");
            Eq(10, CountOf(horde, common), "兽潮普通 10");
            Eq(5, CountOf(horde, seasonal), "兽潮时令 5");

            // 岚潮后没岚染的本体：只掉本体那份，和岚潮前一样。
            var flipped = Ctx(BestiaryDropSource.Common, b); flipped.AfterFlip = true;
            Eq(0, Total(RollWith(flipped, 0.99f)), "岚潮后本体没掷中什么都没有");
            Eq(1, CountOf(RollWith(flipped, 0f), common), "岚潮后本体掷中照掉普通材料");
            Eq(0, CountOf(RollWith(flipped, 0f), BestiaryItemIds.StormCrystal), "岚潮后没岚染的不掉岚晶");

            // 岚染变种：另加岚染材料 60% 与岚晶 1。
            var storm = Ctx(BestiaryDropSource.Rare, b); storm.StormVariant = true; storm.AfterFlip = true;
            List<BestiaryDrop> stormHit = RollWith(storm, 0.59f);
            Eq(1, CountOf(stormHit, BestiaryItemIds.StormMaterial(b)), "岚染材料 60% 掷中");
            Eq(1, CountOf(stormHit, BestiaryItemIds.StormCrystal), "岚染变种岚晶 1");
            Eq(0, CountOf(RollWith(storm, 0.61f), BestiaryItemIds.StormMaterial(b)), "岚染材料 60% 没掷中");
        }

        // 风痕：岚晶 3；小动物：生肉 1，金色另掉金毛团。
        Eq(3, CountOf(RollWith(new BestiaryDropContext { Source = BestiaryDropSource.Windscar, Biome = -1 }), BestiaryItemIds.StormCrystal), "风痕岚晶 3");
        List<BestiaryDrop> critter = RollWith(new BestiaryDropContext { Source = BestiaryDropSource.Critter, Biome = -1 });
        Eq(1, CountOf(critter, BestiaryItemIds.RawMeat), "小动物生肉 1");
        Eq(0, CountOf(critter, BestiaryItemIds.GoldenFluff), "普通小动物不掉金毛团");
        Eq(1, CountOf(RollWith(new BestiaryDropContext { Source = BestiaryDropSource.Critter, Biome = -1, Golden = true }), BestiaryItemIds.GoldenFluff), "金色小动物掉金毛团");

        // 沾上岚染的原版敌人与守备队员：岚晶 1 必掉，不掷骰；翻转前没有。
        Eq(0, Total(RollWith(new BestiaryDropContext { Source = BestiaryDropSource.StormGuard, Biome = 0 })), "翻转前不掉");
        Eq(1, CountOf(RollWith(new BestiaryDropContext { Source = BestiaryDropSource.StormGuard, Biome = 0, AfterFlip = true }, 0.99f), BestiaryItemIds.StormCrystal), "沾岚染的必掉 1 岚晶");
        Eq(0, Total(RollWith(new BestiaryDropContext { Source = BestiaryDropSource.None, Biome = 0, AfterFlip = true })), "未知来源不掉");

        // 同一件合并成一条。
        var merged = new List<BestiaryDrop>();
        BestiaryDropRules.Add(merged, BestiaryItemIds.StormCrystal, 2);
        BestiaryDropRules.Add(merged, BestiaryItemIds.StormCrystal, 3);
        BestiaryDropRules.Add(merged, 0, 3);
        BestiaryDropRules.Add(merged, BestiaryItemIds.RawMeat, 0);
        Eq(1, merged.Count, "同一件合并、无效的不加");
        Eq(5, merged[0].Count, "合并后的数量");
    }

    /// <summary>名册 2.4 与计划 6.4 的四种录入状态：两个「第一次打倒」各记各的，岚化巢穴主固定 4 核。</summary>
    private static void DropBlueprintStates()
    {
        for (int b = 0; b < BestiaryItemIds.BiomeCount; b++)
        {
            int core = BestiaryItemIds.Material(b, 3), lairBp = BestiaryItemIds.Blueprint(b, false), stormBp = BestiaryItemIds.Blueprint(b, true);

            var first = Ctx(BestiaryDropSource.Lair, b); first.FirstKill = true;
            List<BestiaryDrop> d = RollWith(first);
            Eq(2, CountOf(d, core), "巢穴主没录入 2 核");
            Eq(1, CountOf(d, lairBp), "第一次打倒必掉巢穴蓝图（不掷骰）");
            Eq(1, CountOf(RollWith(Ctx(BestiaryDropSource.Lair, b), 0.24f), lairBp), "之后每次 25% 掷中");
            Eq(0, CountOf(RollWith(Ctx(BestiaryDropSource.Lair, b), 0.26f), lairBp), "之后每次 25% 没掷中");
            var recorded = Ctx(BestiaryDropSource.Lair, b); recorded.FirstKill = true; recorded.LairBlueprintRecorded = true;
            d = RollWith(recorded);
            Eq(3, CountOf(d, core), "录入之后多掉 1 核");
            Eq(0, CountOf(d, lairBp), "录入之后不再掉蓝图");

            bool[] tf = { false, true };
            foreach (bool lairRec in tf)
                foreach (bool stormRec in tf)
                    foreach (bool firstStorm in tf)
                        foreach (bool firstLair in tf)
                        {
                            var c = Ctx(BestiaryDropSource.StormLair, b);
                            c.LairBlueprintRecorded = lairRec; c.StormBlueprintRecorded = stormRec;
                            c.FirstStormLairKill = firstStorm; c.FirstKill = firstLair; c.AfterFlip = true;
                            string label = "岚化巢穴主 录入(" + lairRec + "," + stormRec + ") 首杀(" + firstStorm + "," + firstLair + ") 群系 " + b;
                            List<BestiaryDrop> hit = RollWith(c, 0f, 0f);
                            List<BestiaryDrop> miss = RollWith(c, 0.99f, 0.99f);
                            Eq(4, CountOf(hit, core), label + " 固定 4 核");
                            Eq(4, CountOf(miss, core), label + " 固定 4 核（没掷中）");
                            Eq(15, CountOf(hit, BestiaryItemIds.StormCrystal), label + " 岚晶 15");
                            Eq(stormRec ? 0 : 1, CountOf(hit, stormBp), label + " 岚化蓝图（掷中）");
                            Eq(lairRec ? 0 : 1, CountOf(hit, lairBp), label + " 补掉巢穴蓝图（掷中）");
                            Eq(!stormRec && firstStorm ? 1 : 0, CountOf(miss, stormBp), label + " 岚化蓝图（没掷中只看首杀）");
                            Eq(!lairRec && firstStorm ? 1 : 0, CountOf(miss, lairBp), label + " 巢穴蓝图（没掷中只看岚化首杀，翻转前首杀不算）");
                        }
        }
        Check(BestiaryDropRules.BlueprintDrops(true, false, delegate { throw new InvalidOperationException("首杀不该掷骰"); }), "首杀必掉不掷骰");
        Check(!BestiaryDropRules.BlueprintDrops(true, true, delegate { throw new InvalidOperationException("录入后不该掷骰"); }), "录入后不掉不掷骰");
    }

    /// <summary>
    /// 名册 3.6 的「掉落期望」列逐行复算（只算材料、岚晶、巢穴核，不算蓝图与官方尸体箱）。
    /// 掷骰按 20 格中点穷举三次（60%、70%、25%、30% 都是 1/20 的整数倍，所以是精确期望，不是抽样）。
    /// </summary>
    private static void DropExpectationsMatchRoster()
    {
        ExpectRow("翻转前本体普通", BestiaryDropSource.Common, false, false, false, new[] { 72, -1, 312 });
        ExpectRow("翻转前本体精英", BestiaryDropSource.Elite, false, false, false, new[] { 480, -1, 2080 });
        ExpectRow("翻转前巢穴主（没录入）", BestiaryDropSource.Lair, false, false, false, new[] { 4800, 10400, 20800 });
        ExpectRow("翻转前巢穴主（录入后）", BestiaryDropSource.Lair, false, false, true, new[] { 7200, 15600, 31200 });
        ExpectRow("岚潮后本体普通", BestiaryDropSource.Common, true, false, false, new[] { 72, 156, 312 });
        ExpectRow("岚潮后本体夜行", BestiaryDropSource.Night, true, false, false, new[] { 168, 364, 728 });
        ExpectRow("岚潮后本体天气", BestiaryDropSource.Weather, true, false, false, new[] { 168, 364, 728 });
        ExpectRow("岚潮后本体精英", BestiaryDropSource.Elite, true, false, false, new[] { 480, 1040, 2080 });
        ExpectRow("岚染普通", BestiaryDropSource.Common, true, true, false, new[] { 1160, 1580, 2360 });
        ExpectRow("岚染夜行", BestiaryDropSource.Night, true, true, false, new[] { 1256, 1788, 2776 });
        ExpectRow("岚染稀有", BestiaryDropSource.Rare, true, true, false, new[] { 2048, 3504, 6208 });
        ExpectRow("岚染精英", BestiaryDropSource.Elite, true, true, false, new[] { 1568, 2464, 4128 });
        ExpectRow("岚化巢穴主（没录入）", BestiaryDropSource.StormLair, true, false, false, new[] { 21600, 32800, 53600 });
        ExpectRow("岚化巢穴主（录入后）", BestiaryDropSource.StormLair, true, false, true, new[] { 21600, 32800, 53600 });
        ExpectRow("沾岚染的原版敌人", BestiaryDropSource.StormGuard, true, false, false, new[] { 800, 800, 800 });
        ExpectRow("风痕", BestiaryDropSource.Windscar, true, false, false, new[] { 2400, 2400, 2400 });
    }

    private static void ExpectRow(string label, BestiaryDropSource source, bool afterFlip, bool stormVariant, bool recorded, int[] expected)
    {
        for (int i = 0; i < TierBiomes.Length; i++)
        {
            if (expected[i] < 0) continue;
            var c = new BestiaryDropContext
            {
                Source = source, Biome = TierBiomes[i], AfterFlip = afterFlip, StormVariant = stormVariant,
                LairBlueprintRecorded = recorded, StormBlueprintRecorded = recorded,
            };
            double value = Expectation(c);
            Check(Math.Abs(value - expected[i]) < 0.001, "名册 3.6「" + label + "」" + (i * 2 + 1) + " 档：期望 " + expected[i] + "，实际 " + value);
        }
    }

    private static double Expectation(BestiaryDropContext c)
    {
        const int Grid = 20;
        double sum = 0;
        int outcomes = 0;
        for (int a = 0; a < Grid; a++)
            for (int b = 0; b < Grid; b++)
                for (int d = 0; d < Grid; d++)
                {
                    List<BestiaryDrop> drops = RollWith(c, (a + 0.5f) / Grid, (b + 0.5f) / Grid, (d + 0.5f) / Grid);
                    foreach (BestiaryDrop drop in drops)
                        if (BestiaryItemCatalog.KindOf(drop.TypeId) != BestiaryItemKind.Blueprint)
                            sum += drop.Count * (double)BestiaryItemCatalog.ValueOf(drop.TypeId);
                    outcomes++;
                }
        return sum / outcomes;
    }

    /// <summary>名册 3.6：N = ⌈(C − D) ÷ 800⌉ 夹在 5–20，C = 生命 × 0.638 × max(1, (身甲 + 1) ÷ 2)；同一组输入算两遍一样。</summary>
    private static void DropStormedBossCrystals()
    {
        Eq(5, BestiaryDropRules.StormedBossCrystals(1000f, 0f, 0f), "算出来 1 颗 → 至少 5 颗");
        Eq(5, BestiaryDropRules.StormedBossCrystals(2500f, 0f, 9000f), "自身掉落很多也至少 5 颗");
        Eq(14, BestiaryDropRules.StormedBossCrystals(10000f, 3f, 2000f), "身甲 3 → 系数 2：12760 − 2000 → 14 颗");
        Eq(20, BestiaryDropRules.StormedBossCrystals(12000f, 5f, 0f), "封顶 20 颗");
        Eq(BestiaryDropRules.StormedBossCrystals(9321f, 2f, 1234f), BestiaryDropRules.StormedBossCrystals(9321f, 2f, 1234f), "同输入两遍一样");
        Eq(5, BestiaryDropRules.StormedBossCrystals(0f, 0f, 0f), "读不到生命按下限");
    }
}
