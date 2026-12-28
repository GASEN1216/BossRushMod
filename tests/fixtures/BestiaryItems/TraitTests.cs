using System;
using BossRush;

// PC3：9 把群系武器的特性与 18 套的条件效果（纯判据）。期望独立抄一份（名册 2.3 秒伤上限、计划给的特性对应），不从生产读期望。
internal static partial class Program
{
    // 群系下标 → 特性（零号区流血 … 天空岛落点溅射）。
    private static readonly string[] WantTraits = { "bleed", "pin", "ignite", "pierce", "pull", "mark", "frost", "chain", "burst" };

    private static void TraitTests()
    {
        TraitTable();
        TraitDpsCaps();
        TraitRules();
        StormRhythm();
        SetConditionTable();
    }

    private static void TraitTable()
    {
        Eq(9, BestiaryItemCatalog.TraitCount, "9 种特性");
        Eq(9, BestiaryItemCatalog.TraitIds.Length, "特性 id 9 个");
        for (int b = 0; b < BestiaryItemIds.BiomeCount; b++)
        {
            Eq(WantTraits[b], BestiaryItemCatalog.TraitIds[b], "群系 " + b + " 的特性");
            int weapon = BestiaryItemIds.Gear(b, BestiaryItemIds.GearWeapon, false);
            int storm = BestiaryItemIds.Gear(b, BestiaryItemIds.GearWeapon, true);
            Eq(b, BestiaryItemCatalog.TraitOf(weapon), "本体武器特性 = 群系 " + b);
            Eq(b, BestiaryItemCatalog.TraitOf(storm), "岚染武器特性同本体 " + b);
            Eq(-1, BestiaryItemCatalog.TraitOf(BestiaryItemIds.Gear(b, BestiaryItemIds.GearHead, false)), "头盔没有武器特性 " + b);
            Eq(-1, BestiaryItemCatalog.TraitOf(BestiaryItemIds.Gear(b, BestiaryItemIds.GearArmor, true)), "护甲没有武器特性 " + b);
        }
        Eq(-1, BestiaryItemCatalog.TraitOf(0), "0 不是武器");
        Eq(-1, BestiaryItemCatalog.TraitOf(BestiaryItemIds.First), "材料不是武器");
        Eq(BestiaryItemCatalog.TraitPierce, BestiaryItemCatalog.MeleeWeaponBiome, "草叉（近战）是穿刺");
    }

    /// <summary>单体持续秒伤：本体不超过 132，岚染不超过 190；风暴区岚染在祝融档（≥ 185）；注射枪的标记增伤算进去。</summary>
    private static void TraitDpsCaps()
    {
        for (int b = 0; b < BestiaryItemIds.BiomeCount; b++)
        {
            int weapon = BestiaryItemIds.Gear(b, BestiaryItemIds.GearWeapon, false);
            int storm = BestiaryItemIds.Gear(b, BestiaryItemIds.GearWeapon, true);
            float dps = BestiaryItemCatalog.EffectiveSingleTargetDps(weapon);
            float sdps = BestiaryItemCatalog.EffectiveSingleTargetDps(storm);
            Check(dps <= 132f + 1e-3f, "本体单体秒伤不超过 132：群系 " + b + " = " + dps);
            Check(Math.Abs(sdps - 190f) <= 1e-3f, "岚染持续秒伤等于 190，群系 " + b + " = " + sdps);
            Check(sdps > dps, "岚染比本体强 " + b);
            Eq(132f, BestiaryItemCatalog.DpsCapOf(weapon), "本体上限 " + b);
            Eq(190f, BestiaryItemCatalog.DpsCapOf(storm), "岚染上限 " + b);
            Check(dps >= RosterDps[RosterTier[b] - 1] - 1e-3f, "特性不削名册秒伤 " + b);
        }
        // 注射枪（J-Lab）标记 +8% 后 129.6 / 190。
        float jl = BestiaryItemCatalog.EffectiveSingleTargetDps(BestiaryItemIds.Gear(5, BestiaryItemIds.GearWeapon, false));
        float jls = BestiaryItemCatalog.EffectiveSingleTargetDps(BestiaryItemIds.Gear(5, BestiaryItemIds.GearWeapon, true));
        Check(Math.Abs(jl - 129.6f) < 0.01f, "注射枪本体 129.6，实际 " + jl);
        Check(Math.Abs(jls - 190f) < 0.01f, "注射枪岚染 190，实际 " + jls);
        float sz = BestiaryItemCatalog.EffectiveSingleTargetDps(BestiaryItemIds.Gear(7, BestiaryItemIds.GearWeapon, true));
        Check(sz >= 185f && sz <= 190f, "风暴区岚染在祝融档（约 188），实际 " + sz);
        // 连锁与溅射只打别的敌人：单体秒伤就是名册秒伤。
        Eq(130f, BestiaryItemCatalog.EffectiveSingleTargetDps(BestiaryItemIds.Gear(7, BestiaryItemIds.GearWeapon, false)), "电弧手枪单体 = 名册 130");
        Eq(130f, BestiaryItemCatalog.EffectiveSingleTargetDps(BestiaryItemIds.Gear(8, BestiaryItemIds.GearWeapon, false)), "浮石投掷器单体 = 名册 130");
    }

    private static void StormRhythm()
    {
        var move = new StormWeaponRhythm();
        Check(!move.Refilled(4), "空仓拿起再填弹不触发");
        move.Shot(2);
        Check(!move.Refilled(5), "提前补弹不触发");
        move.Shot(1);
        Check(!move.Refilled(0) && move.Refilled(1) && !move.Refilled(2), "打空后第一颗进膛只出一次锈浪");
        Check(!StormWeaponRhythm.LastRound(0) && !StormWeaponRhythm.LastRound(2) && StormWeaponRhythm.LastRound(1), "扣弹前末发");
        Check(!move.Stab(.1f) && !move.Stab(.7f) && !move.Stab(2.3f), "草叉超时不接招");
        Check(!move.Stab(2.9f) && move.Stab(3.5f) && !move.Stab(4.1f), "第三戳后重新计数");
        Check(!move.Aim(true, true, false, 10f) && !move.Aim(true, false, false, 11f)
              && !move.Aim(true, true, true, 11.2f), "冰霜狙移动打断");
        Check(!move.Aim(true, true, false, 12f) && !move.Aim(false, true, false, 13f)
              && !move.Aim(true, true, true, 13.2f), "关镜清空蓄力");
        Check(!move.Aim(true, true, false, 14f) && move.Aim(true, true, true, 15.1f)
              && !move.Aim(true, true, true, 15.2f), "瞄满一次只出一列冰脊");
        Check(!StormWeaponRhythm.Hoist(false, 3f, 2f, 2.1f, 2.16f)
              && StormWeaponRhythm.Hoist(false, 3f, 2f, 2.1f, 2.3f), "先拉满再顶");
        Check(!StormWeaponRhythm.Hoist(true, 3f, 2f, 2.3f, 2.4f)
              && !StormWeaponRhythm.Hoist(false, 3f, 2f, 1.1f, 2.4f)
              && !StormWeaponRhythm.Hoist(false, 3f, 2f, 4f, 4f), "首领、旧松手和超时不顶");
        Check(!StormWeaponRhythm.Conducts(false, false) && StormWeaponRhythm.Conducts(false, true)
              && StormWeaponRhythm.Conducts(true, false), "只有带电和湿身目标导电");
        Eq(3, StormWeaponRhythm.MaxStones, "最多三块真掩体");
        string[] families = { "gz_lair_rustslime", "wh_lair_stackworm", "ls_lair_coalgolem", "fm_lair_haystack",
            "tg_lair_mudeel", "jl_lair_vat", "ta_lair_iceworm", "sz_lair_thundercloud", "si_lair_floatstone" };
        int[] counters = { 6, 3, 4, 2, 7, 1, 0, 8, 5 };
        for (int i = 0; i < families.Length; i++)
            for (int j = 0; j < families.Length; j++)
            {
                int id = BestiaryItemIds.Gear(j, BestiaryItemIds.GearWeapon, true);
                bool good = StormBossRules.Counters(families[i], id);
                Check(good == (counters[i] == j), "巢主克制配错 " + families[i] + " / " + id);
                if (good) Eq(375f, StormBossRules.BreakDamage / StormBossRules.CounterFactor, "对应武器半伤断招");
            }
    }

    private static void TraitRules()
    {
        // Boss 吃不吃控制
        Check(BestiaryItemCatalog.TakesControl(false), "普通怪吃控制");
        Check(!BestiaryItemCatalog.TakesControl(true), "Boss 不吃拉近 / 钉住 / 击退");
        Eq(0.35f, BestiaryItemCatalog.ScaledSlow(0.35f, false), "普通怪减速原样");
        Check(Math.Abs(BestiaryItemCatalog.ScaledSlow(0.35f, true) - 0.175f) < 1e-5f, "Boss 减速减半");
        // 钉枪叠层：5 发叠满，过期从 0 起
        float s = 0f, until = 0f;
        for (int i = 0; i < 4; i++) { s = BestiaryItemCatalog.PinStack(s, until, 1f + i * 0.1f); until = 1f + i * 0.1f + BestiaryItemCatalog.PinSlowSeconds; }
        Check(!BestiaryItemCatalog.PinTriggers(s, false, 0f, 1.4f), "4 发还没叠满");
        s = BestiaryItemCatalog.PinStack(s, until, 1.4f);
        Check(Math.Abs(s - 0.4f) < 1e-5f, "5 发叠满 0.4，实际 " + s);
        Check(BestiaryItemCatalog.PinTriggers(s, false, 0f, 1.4f), "叠满就钉");
        Check(!BestiaryItemCatalog.PinTriggers(s, true, 0f, 1.4f), "Boss 不钉");
        Check(!BestiaryItemCatalog.PinTriggers(s, false, 3f, 1.4f), "冷却里不钉");
        Check(Math.Abs(BestiaryItemCatalog.PinStack(s, 3.4f, 1.5f) - 0.4f) < 1e-5f, "叠满后不超过上限");
        Check(Math.Abs(BestiaryItemCatalog.PinStack(0.32f, 2f, 5f) - 0.08f) < 1e-5f, "过期了从 0 起叠");
        // 鱼叉拉近
        Eq(0f, BestiaryItemCatalog.PullTravel(1.8f), "已在 1.8 米内不拉");
        Eq(0f, BestiaryItemCatalog.PullTravel(1f), "贴脸不拉");
        Check(Math.Abs(BestiaryItemCatalog.PullTravel(3f) - 1.2f) < 1e-5f, "3 米拉 1.2 米");
        Eq(3f, BestiaryItemCatalog.PullTravel(20f), "远处最多拉 3 米");
        // 标记、连锁、溅射
        Check(Math.Abs(BestiaryItemCatalog.MarkedDamage(100f, true) - 108f) < 1e-4f, "标记 +8%");
        Eq(100f, BestiaryItemCatalog.MarkedDamage(100f, false), "没标记原样");
        Check(Math.Abs(BestiaryItemCatalog.ChainDamage(50f, 0) - 20f) < 1e-4f, "连锁每跳 40%");
        Check(Math.Abs(BestiaryItemCatalog.ChainDamage(50f, 1) - 20f) < 1e-4f, "第二跳也是 40%");
        Eq(0f, BestiaryItemCatalog.ChainDamage(50f, 2), "只跳 2 次");
        Eq(0f, BestiaryItemCatalog.ChainDamage(0f, 0), "没伤害不跳");
        Check(Math.Abs(BestiaryItemCatalog.BurstDamage(130f) - 65f) < 1e-4f, "溅射 50%");
        // 岚染触电：几率与同一目标 1 秒冷却
        Check(BestiaryItemCatalog.StormShocks(0.1f, -10f, 0f), "几率内、没冷却就触电");
        Check(!BestiaryItemCatalog.StormShocks(0.3f, -10f, 0f), "几率外不触电");
        Check(!BestiaryItemCatalog.StormShocks(0.1f, 0f, 0.5f), "1 秒内同一目标不再触电");
        Check(BestiaryItemCatalog.StormShocks(0.1f, 0f, 1f), "满 1 秒可再触电");
        // 数值合理范围
        Check(BestiaryItemCatalog.BleedChancePerPellet > 0f && BestiaryItemCatalog.BleedChancePerPellet <= 0.5f, "流血几率 (0, 0.5]");
        Check(BestiaryItemCatalog.IgniteChance > 0f && BestiaryItemCatalog.IgniteChance <= 1f, "点燃几率 (0, 1]");
        Check(BestiaryItemCatalog.FrostSlow > 0f && BestiaryItemCatalog.FrostSlow < 0.6f, "冰霜减速 (0, 0.6)");
        Check(BestiaryItemCatalog.PitchforkArmorPiercing > 0f, "草叉有穿甲");
    }

    private static void SetConditionTable()
    {
        int gz = 0, wh = 1, ls = 2, fm = 3, tg = 4, jl = 5, ta = 6, sz = 7, si = 8;
        for (int storm = 0; storm < 2; storm++)
        {
            int o = storm * BestiaryItemIds.BiomeCount;
            Eq(GearSetRegistry.CondSneak, GearSetRegistry.Conditions(gz + o, false, 0f, -1f, false, false), "零号区不奔跑就潜行 " + storm);
            Eq(0, GearSetRegistry.Conditions(gz + o, true, 0f, -1f, false, false), "零号区奔跑不潜行 " + storm);
            Eq(0, GearSetRegistry.Conditions(fm + o, false, 1.9f, -1f, false, false), "农场镇站定不到 2 秒不算 " + storm);
            Eq(GearSetRegistry.CondStill, GearSetRegistry.Conditions(fm + o, false, 2f, -1f, false, false), "农场镇站定 2 秒 " + storm);
            Eq(GearSetRegistry.CondHurtBoost, GearSetRegistry.Conditions(ls + o, true, 0f, 0.5f, false, false), "末班挨打后加速 " + storm);
            Eq(0, GearSetRegistry.Conditions(ls + o, true, 0f, 2.5f, false, false), "末班 2.5 秒后不加速 " + storm);
            Eq(0, GearSetRegistry.Conditions(ls + o, true, 0f, -1f, false, false), "末班没挨打不加速 " + storm);
            Eq(GearSetRegistry.CondWade, GearSetRegistry.Conditions(tg + o, false, 0f, -1f, true, false), "潮闸镇涉水 " + storm);
            Eq(0, GearSetRegistry.Conditions(tg + o, false, 0f, -1f, false, true), "潮闸镇不涉水不补 " + storm);
            Eq(GearSetRegistry.CondStormWeather, GearSetRegistry.Conditions(sz + o, true, 0f, -1f, false, true), "风暴区暴风天加速 " + storm);
            Eq(0, GearSetRegistry.Conditions(sz + o, true, 0f, -1f, false, false), "风暴区晴天不加 " + storm);
            foreach (int b in new[] { wh, jl, ta, si })
                Eq(0, GearSetRegistry.Conditions(b + o, false, 99f, 0f, true, true), "群系 " + b + " 没有属性类条件 " + storm);
            Check(GearSetRegistry.ListensToHits(wh + o) && GearSetRegistry.ListensToHits(ls + o), "仓库区与末班听受击 " + storm);
            Check(!GearSetRegistry.ListensToHits(gz + o) && !GearSetRegistry.ListensToHits(si + o), "别的套不听受击 " + storm);
            Check(GearSetRegistry.KnocksBack(wh + o, true, false), "仓库区近战击退 " + storm);
            Check(!GearSetRegistry.KnocksBack(wh + o, true, true), "Boss 不被击退 " + storm);
            Check(!GearSetRegistry.KnocksBack(wh + o, false, false), "枪打中不击退 " + storm);
            Check(!GearSetRegistry.KnocksBack(gz + o, true, false), "别的套不击退 " + storm);
            Check(GearSetRegistry.SlowsFall(si + o) && !GearSetRegistry.SlowsFall(sz + o), "只有天空岛下落减速 " + storm);
        }
        Eq(-1, GearSetRegistry.SetBiome(-1), "不成套没有群系");
        Eq(0, GearSetRegistry.Conditions(-1, false, 99f, 0f, true, true), "不成套没有条件");
        // 涉水：齐腰水里补回 ×0.6（1 / 0.6 − 1），没头与游泳不算
        Check(Math.Abs((1f + GearSetRegistry.WadeCompensation()) * 0.6f - 1f) < 1e-5f, "涉水补偿正好抵掉 ×0.6");
        Check(GearSetRegistry.Wading(true, false, false), "齐腰水算涉水");
        Check(!GearSetRegistry.Wading(true, true, false) && !GearSetRegistry.Wading(true, false, true) && !GearSetRegistry.Wading(false, false, false), "没头 / 游泳 / 岸上不算");
        // 暴风天：官方枚举 Stormy_I = 3、Stormy_II = 4；基地不算
        Check(GearSetRegistry.StormWeather(3, false) && GearSetRegistry.StormWeather(4, false), "两级风暴都算");
        Check(!GearSetRegistry.StormWeather(3, true), "基地不算");
        Check(!GearSetRegistry.StormWeather(0, false) && !GearSetRegistry.StormWeather(2, false) && !GearSetRegistry.StormWeather(22, false), "晴 / 雨 / 雪不算");
        // 每个条件位都挂得出属性；被发现的距离是乘法减少，速度是乘法增加
        foreach (int c in new[] { GearSetRegistry.CondSneak, GearSetRegistry.CondStill, GearSetRegistry.CondHurtBoost, GearSetRegistry.CondWade, GearSetRegistry.CondStormWeather })
        {
            string a, b2;
            float v;
            GearSetRegistry.ConditionStats(c, out a, out b2, out v);
            Check(!string.IsNullOrEmpty(a) && v != 0f, "条件位 " + c + " 有属性有值");
            if (a == GearSetRegistry.StatVisible) Check(v < 0f && v > -1f && b2 == null, "被发现的距离只减不归零 " + c);
            else Check(a == GearSetRegistry.StatWalk && b2 == GearSetRegistry.StatRun && v > 0f, "速度条件挂走与跑 " + c);
        }
        string na, nb;
        float nv;
        GearSetRegistry.ConditionStats(0, out na, out nb, out nv);
        Check(na == null && nb == null && nv == 0f, "没有条件位不挂");
    }
}
