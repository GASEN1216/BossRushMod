using System;
using System.Collections.Generic;
using BossRush;

// 百兽志 12 种消耗品的纯判据回归（PC1；生产文件 Bestiary/Consumables/BestiaryConsumableRules.cs）。Check 在 Program.cs。
// 每条拒收配一条刚好通过的边界；诱饵按计划 6.3「同一个随机数」逐种子核对；绝缘贴照官方 Health.ElementFactor 的电那一支核「正好减半」。
// 用掉、免疫、落雷改劈、夹住、聚拢、赶开这些运行时行为在 BestiaryConsumables.cs，由 F3 全自动 BEST_AUTO_PC1_* 实机验收。
internal static partial class Program
{
    private static void ConsumableTests()
    {
        ConsumableIds();
        ConsumableJudgeRejectsWithBoundary();
        ConsumableLureSameRandomNumber();
        ConsumableBoltsAndStake();
        ConsumableRepelByDataFields();
        ConsumableTrapAndFall();
        ConsumableInsulationHalves();
        ConsumableBaitAndWards();
    }

    private static readonly BestiaryConsumable[] AllConsumables =
    {
        BestiaryConsumable.SeedBait, BestiaryConsumable.SpikeTrap, BestiaryConsumable.BeeswaxCandle, BestiaryConsumable.TideMossSalve,
        BestiaryConsumable.Neutralizer, BestiaryConsumable.HeatPatch, BestiaryConsumable.LightningStake, BestiaryConsumable.PumicePowder,
        BestiaryConsumable.Lure, BestiaryConsumable.RepellentSmoke, BestiaryConsumable.LairToken, BestiaryConsumable.InsulatingPatch,
    };

    private static void ConsumableIds()
    {
        Check(AllConsumables.Length == 12, "PC1 管 12 件");
        var seen = new HashSet<int>();
        foreach (BestiaryConsumable k in AllConsumables)
        {
            int id = BestiaryConsumableRules.TypeIdOf(k);
            Check(id >= BestiaryItemIds.ConsumableFirst && id < BestiaryItemIds.ConsumableFirst + BestiaryItemIds.ConsumableCount, "编号在消耗品段: " + k);
            Check(seen.Add(id), "编号不重: " + k);
            Check(BestiaryConsumableRules.KindOf(id) == k, "编号往返一致: " + k);
        }
        Check(BestiaryConsumableRules.KindOf(BestiaryItemIds.SealingTape) == BestiaryConsumable.None, "封箱胶带归 P11，不归这里");
        Check(BestiaryConsumableRules.KindOf(BestiaryItemIds.BeastTideHorn) == BestiaryConsumable.None, "兽潮号角归 P8，不归这里");
        Check(BestiaryConsumableRules.KindOf(0) == BestiaryConsumable.None && BestiaryConsumableRules.TypeIdOf(BestiaryConsumable.None) == 0, "None 往返");
        Check(BestiaryConsumableRules.KindOf(BestiaryItemIds.ConsumableFirst - 1) == BestiaryConsumable.None, "消耗品段前一个不算");
        Check(!BestiaryConsumableRules.RaidOnly(BestiaryConsumable.LairToken) && BestiaryConsumableRules.RaidOnly(BestiaryConsumable.Lure)
            && !BestiaryConsumableRules.RaidOnly(BestiaryConsumable.None), "巢穴信物基地也能用，其余只在出击里");
    }

    private static BestiaryUseState Usable()
    {
        return new BestiaryUseState { IsMain = true, InRaid = true, Active = false, TrapsArmed = 0, RareOut = 0, RareFamilies = 1, LedgerWritable = true, TokenPending = false };
    }

    private static void ConsumableJudgeRejectsWithBoundary()
    {
        foreach (BestiaryConsumable k in AllConsumables)
            Check(BestiaryConsumableRules.Judge(k, Usable()) == BestiaryUseVerdict.Use, "都满足时能用: " + k);
        Check(BestiaryConsumableRules.Judge(BestiaryConsumable.None, Usable()) == BestiaryUseVerdict.NotMain, "不是 PC1 的不能用");

        BestiaryUseState s = Usable(); s.IsMain = false;
        foreach (BestiaryConsumable k in AllConsumables)
            Check(BestiaryConsumableRules.Judge(k, s) == BestiaryUseVerdict.NotMain, "不是主角不能用: " + k);

        s = Usable(); s.InRaid = false;
        foreach (BestiaryConsumable k in AllConsumables)
            Check(BestiaryConsumableRules.Judge(k, s) == (k == BestiaryConsumable.LairToken ? BestiaryUseVerdict.Use : BestiaryUseVerdict.NotInRaid),
                "出击外只有巢穴信物能用: " + k);

        // 诱饵：稀有已出 1 只用不了、0 只能用；已用过用不了；没有稀有家族用不了、1 个能用；开图已掷中也照用（照扣）。
        s = Usable(); s.RareOut = BestiaryRules.RarePerRaid;
        Check(BestiaryConsumableRules.Judge(BestiaryConsumable.Lure, s) == BestiaryUseVerdict.RareAlreadyOut, "稀有已出：诱饵用不了");
        s.RareOut = BestiaryRules.RarePerRaid - 1;
        Check(BestiaryConsumableRules.Judge(BestiaryConsumable.Lure, s) == BestiaryUseVerdict.Use, "稀有差一只：诱饵能用");
        s = Usable(); s.Active = true;
        Check(BestiaryConsumableRules.Judge(BestiaryConsumable.Lure, s) == BestiaryUseVerdict.AlreadyActive, "本趟用过诱饵：第二个用不了");
        s = Usable(); s.RareFamilies = 0;
        Check(BestiaryConsumableRules.Judge(BestiaryConsumable.Lure, s) == BestiaryUseVerdict.NoRareHere, "没有稀有家族：诱饵用不了");
        s.RareFamilies = 1;
        Check(BestiaryConsumableRules.Judge(BestiaryConsumable.Lure, s) == BestiaryUseVerdict.Use, "一个稀有家族：诱饵能用");
        s = Usable(); s.RareOut = BestiaryRules.RarePerRaid; s.Active = true;
        Check(BestiaryConsumableRules.Judge(BestiaryConsumable.Lure, s) == BestiaryUseVerdict.RareAlreadyOut, "稀有已出先于已用过");

        // 巢穴信物：存档写不进去 / 已有一枚待生效用不了。
        s = Usable(); s.LedgerWritable = false;
        Check(BestiaryConsumableRules.Judge(BestiaryConsumable.LairToken, s) == BestiaryUseVerdict.LedgerUnavailable, "存档写不进去：信物用不了");
        s = Usable(); s.TokenPending = true;
        Check(BestiaryConsumableRules.Judge(BestiaryConsumable.LairToken, s) == BestiaryUseVerdict.TokenPending, "已有一枚待生效：信物用不了（不叠）");
        s = Usable(); s.LedgerWritable = false; s.TokenPending = true;
        Check(BestiaryConsumableRules.Judge(BestiaryConsumable.LairToken, s) == BestiaryUseVerdict.LedgerUnavailable, "存档先判");
        s = Usable(); s.Active = true; s.RareOut = 1; s.TrapsArmed = 3;
        Check(BestiaryConsumableRules.Judge(BestiaryConsumable.LairToken, s) == BestiaryUseVerdict.Use, "信物不看出击里的读数");

        // 道钉夹：放了 3 个没踩的用不了、2 个能用；不看 Active。
        s = Usable(); s.TrapsArmed = BestiaryConsumableRules.TrapMax;
        Check(BestiaryConsumableRules.Judge(BestiaryConsumable.SpikeTrap, s) == BestiaryUseVerdict.TrapsFull, "放满 3 个：道钉夹用不了");
        s.TrapsArmed = BestiaryConsumableRules.TrapMax - 1;
        Check(BestiaryConsumableRules.Judge(BestiaryConsumable.SpikeTrap, s) == BestiaryUseVerdict.Use, "放了 2 个：道钉夹能用");
        Check(BestiaryConsumableRules.TrapMax == 3, "道钉夹最多 3 个");

        // 计时类：还在生效用不了；过期能用（截止时刻那一刻算过期）。
        s = Usable(); s.Active = true;
        foreach (BestiaryConsumable k in AllConsumables)
        {
            if (k == BestiaryConsumable.SpikeTrap || k == BestiaryConsumable.LairToken || k == BestiaryConsumable.Lure) continue;
            Check(BestiaryConsumableRules.Judge(k, s) == BestiaryUseVerdict.AlreadyActive, "还在生效用不了: " + k);
        }
        Check(BestiaryConsumableRules.Active(60f, 59.99f) && !BestiaryConsumableRules.Active(60f, 60f), "截止前算生效、截止那一刻算过期");
    }

    private static void ConsumableLureSameRandomNumber()
    {
        Check(BestiaryConsumableRules.LureRareChance == 0.70f, "诱饵把稀有改按 70% 判");
        Check(BestiaryConsumableRules.LureChance(0.35f) == 0.70f && BestiaryConsumableRules.LureChance(0.9f) == 0.9f, "家族本来更高的不降");
        int rolledOpen = 0, rolledLure = 0, total = 0;
        for (int seed = -2000; seed < 2000; seed++)
        {
            for (int i = 0; i < 4; i++)
            {
                total++;
                bool open = BestiaryRules.RareRolled(seed, i, 0.35f);
                bool lure = BestiaryConsumableRules.LureRolls(seed, i, 0.35f);
                if (open) rolledOpen++;
                if (lure) rolledLure++;
                Check(!open || lure, "开图掷中的用了诱饵仍掷中（同一个数）: " + seed + "/" + i);
                Check(BestiaryConsumableRules.AfterLure(open, seed, i, 0.35f) == lure, "用诱饵后的结果就是按 70% 判同一个数: " + seed + "/" + i);
                Check(BestiaryConsumableRules.AfterLure(true, seed, i, 0.35f), "开图已掷中的不会因为诱饵掉: " + seed + "/" + i);
            }
        }
        double open35 = rolledOpen / (double)total, lure70 = rolledLure / (double)total;
        Check(Math.Abs(open35 - 0.35) < 0.02, "开图约 35%: " + open35);
        Check(Math.Abs(lure70 - 0.70) < 0.02, "用诱饵后约 70%（不是重掷的 80.5%）: " + lure70);
    }

    private static void ConsumableBoltsAndStake()
    {
        var bolts = new List<string>();
        foreach (BestiaryAbility a in BestiaryAbilityRules.Catalog) if (BestiaryConsumableRules.IsBolt(a)) bolts.Add(a.Id);
        foreach (BestiaryAbility a in StormSurgeRules.Affixes) if (BestiaryConsumableRules.IsBolt(a)) bolts.Add(a.Id);
        bolts.Sort(StringComparer.Ordinal);
        Check(string.Join(",", bolts) == "breaker_arc,chain_lightning,rod_lightning,storm_call_thunder,thunder_call", "落雷就是这五招（含风暴区拟态的跳闸电弧）: " + string.Join(",", bolts));
        Check(!BestiaryConsumableRules.IsBolt(BestiaryAbilityRules.Find("thunderslush_slam")), "落在自己脚下的电招不改劈桩");
        Check(!BestiaryConsumableRules.IsBolt(null), "null 不算");

        Check(BestiaryConsumableRules.StakeSeconds == 30f && BestiaryConsumableRules.StakeRadius == 8f, "引雷桩 30 秒、8 米");
        Check(BestiaryConsumableRules.StakeCatches(10f, 10f, 18f, 10f), "正好 8 米改劈桩");
        Check(!BestiaryConsumableRules.StakeCatches(10f, 10f, 18.01f, 10f), "8.01 米不管");
        Check(BestiaryConsumableRules.StakeCatches(0f, 0f, 5.6f, 5.6f) && !BestiaryConsumableRules.StakeCatches(0f, 0f, 5.66f, 5.66f), "斜向按水平距离");
    }

    private static void ConsumableRepelByDataFields()
    {
        BestiaryCatalogData d = BestiaryCatalog.BuiltIn();
        int candle = 0, smoke = 0;
        foreach (BestiaryFamily f in d.Families)
        {
            bool c = BestiaryConsumableRules.CandleRepels(f), m = BestiaryConsumableRules.SmokeRepels(f);
            if (c) candle++;
            if (m) smoke++;
            if (f.Slot == BestiarySlot.Lair) Check(!c && !m, "巢穴主不怕蜡烛也不怕烟: " + f.Id);
            if (f.When == BestiaryWhen.Night && f.Slot != BestiarySlot.Lair) Check(c, "夜行家族怕蜡烛: " + f.Id);
        }
        Check(candle >= 10 && smoke >= 5, "两样都赶得走一批家族: candle=" + candle + " smoke=" + smoke);
        Check(BestiaryConsumableRules.CandleRepels(Fam(d, "gz_lantern_duck")), "提灯鸭（夜行）怕蜡烛");
        Check(BestiaryConsumableRules.CandleRepels(Fam(d, "sz_thunder_ghost")), "雷光幽灵（穿墙）怕蜡烛");
        Check(!BestiaryConsumableRules.CandleRepels(Fam(d, "gz_scav_duckling")), "拾荒雏鸭不怕蜡烛");
        Check(BestiaryConsumableRules.SmokeRepels(Fam(d, "gz_grass_pup")), "草狼崽（狼底模）怕烟");
        Check(!BestiaryConsumableRules.SmokeRepels(Fam(d, "gz_scav_duckling")), "拾荒雏鸭不怕烟");

        var ghost = new BestiaryFamily { Id = "t_ghost", Slot = BestiarySlot.Common, When = BestiaryWhen.Any, Gait = "phase" };
        Check(BestiaryConsumableRules.CandleRepels(ghost), "白天出的穿墙家族也怕蜡烛");
        ghost.Gait = "Phase";
        Check(!BestiaryConsumableRules.CandleRepels(ghost), "走法按字面认");
        var beast = new BestiaryFamily { Id = "t_beast", Slot = BestiarySlot.Common, When = BestiaryWhen.Any };
        beast.Bases.Add("EnemyPreset_Scav"); beast.Bases.Add("EnemyPreset_Animal_Bear");
        Check(BestiaryConsumableRules.SmokeRepels(beast), "底模里有一个动物就算野兽");
        beast.Slot = BestiarySlot.Event;
        Check(!BestiaryConsumableRules.SmokeRepels(beast), "事件家族不怕烟");
        beast.Slot = BestiarySlot.Lair;
        Check(!BestiaryConsumableRules.SmokeRepels(beast) && !BestiaryConsumableRules.CandleRepels(beast), "巢穴主不怕");
        Check(!BestiaryConsumableRules.CandleRepels(null) && !BestiaryConsumableRules.SmokeRepels(null), "null 不赶");

        Check(BestiaryConsumableRules.CandleRadius == 12f && BestiaryConsumableRules.SmokeRadius == 12f, "蜡烛 12 米、烟 12 米");
        Check(BestiaryConsumableRules.InsideRepel(11.99f, 0f, 12f) && !BestiaryConsumableRules.InsideRepel(12f, 0f, 12f), "正好在圈上的不赶");
        Check(BestiaryEcologyRules.FleeSecondsFor(BestiaryFleeCause.Ward) == BestiaryConsumableRules.RepelFleeSeconds && BestiaryConsumableRules.RepelFleeSeconds == 3f,
            "被赶开跑 3 秒（习性层按 Ward 取时长）");
    }

    private static BestiaryFamily Fam(BestiaryCatalogData d, string id)
    {
        foreach (BestiaryFamily f in d.Families) if (f.Id == id) return f;
        throw new InvalidOperationException("家族不在表里: " + id);
    }

    private static void ConsumableTrapAndFall()
    {
        Check(BestiaryConsumableRules.TrapRootSeconds == 3f, "道钉夹定住 3 秒");
        Check(BestiaryConsumableRules.TrapCatches(0.9f, 0f, 0f) && !BestiaryConsumableRules.TrapCatches(0.91f, 0f, 0f), "水平 0.9 米踩得到、0.91 米踩不到");
        Check(BestiaryConsumableRules.TrapCatches(0f, 1.2f, 0f) && !BestiaryConsumableRules.TrapCatches(0f, 1.21f, 0f), "高差 1.2 米算、1.21 米不算");
        Check(BestiaryConsumableRules.TrapCatches(0f, -1.2f, 0f) && !BestiaryConsumableRules.TrapCatches(0f, -1.21f, 0f), "低处同样");
        Check(BestiaryConsumableRules.TrapTriggers(true, false, false), "敌对、非 Boss、活着：夹");
        Check(!BestiaryConsumableRules.TrapTriggers(true, true, false), "Boss 不触发（夹子留着）");
        Check(!BestiaryConsumableRules.TrapTriggers(false, false, false), "同阵营不触发");
        Check(!BestiaryConsumableRules.TrapTriggers(true, false, true), "死的不触发");

        float v;
        Check(BestiaryConsumableRules.PumiceSeconds == 10f, "浮石粉 10 秒");
        Check(BestiaryConsumableRules.PumiceWeightPercent == 0.2f, "浮石粉轻身：负重上限 +20%");
        Check(BestiaryConsumableRules.ClampFall(false, -9f, out v) && v == -BestiaryConsumableRules.PumiceFallSpeed, "空中下落快：压到 2.5");
        Check(!BestiaryConsumableRules.ClampFall(false, -2.5f, out v) && v == -2.5f, "正好 2.5 不压");
        Check(BestiaryConsumableRules.ClampFall(false, -2.51f, out v), "2.51 压");
        Check(!BestiaryConsumableRules.ClampFall(false, 5f, out v) && v == 5f, "起跳不压");
        Check(!BestiaryConsumableRules.ClampFall(true, -9f, out v) && v == -9f, "地面上不压");
        Check(BestiaryConsumableRules.DevPumiceProof(0f, 0f, 0, 0.6f) == "no_treatment_fall_observed", "无浮石粉离地样本不能通过");
        Check(BestiaryConsumableRules.DevPumiceProof(2.5f, 20f, 0, 0.6f) == "pumice_clamp_not_observed", "未走浮石粉实际限速不能通过");
        Check(BestiaryConsumableRules.DevPumiceProof(3.11f, 20f, 1, 0.6f) == "fall_not_slowed", "有实际限速但峰值超阈仍失败");
        Check(BestiaryConsumableRules.DevPumiceProof(2.5f, 20f, 1, 0.6f) == null, "有离地样本和实际限速且达阈值通过");
    }

    private static void ConsumableInsulationHalves()
    {
        Check(BestiaryConsumableRules.InsulationScale == 0.5f && BestiaryConsumableRules.OfficialRainElectricBonus == 0.2f, "电伤减半；官方雨天 +0.2");
        foreach (float s in new[] { 0f, 0.5f, 1f, 1.3f, 2f })
        {
            foreach (bool rain in new[] { false, true })
            {
                float off = BestiaryConsumableRules.ElectricFactor(s, rain, false);
                float on = BestiaryConsumableRules.ElectricFactor(s, rain, true);
                Check(Math.Abs(on - 0.5f * off) < 1e-5f, "贴上绝缘贴总系数正好减半: S=" + s + " rain=" + rain + " off=" + off + " on=" + on);
            }
        }
        float add, mul;
        BestiaryConsumableRules.InsulationModifiers(false, out add, out mul);
        Check(add == 0f && mul == -0.5f, "不下雨只挂乘 −0.5");
        BestiaryConsumableRules.InsulationModifiers(true, out add, out mul);
        Check(add == -0.2f && mul == -0.5f, "下雨再挂加 −0.2 抵掉官方雨天那 0.2 的一半");
        // 反面：下雨只挂乘法时不是一半（说明补偿那条必要）。
        float naive = 1f * 0.5f + 0.2f, wanted = 0.5f * (1f + 0.2f);
        Check(Math.Abs(naive - wanted) > 0.05f, "只挂乘法在雨天会多出 0.1");
    }

    private static void ConsumableBaitAndWards()
    {
        Check(BestiaryConsumableRules.BaitRadius == 30f && BestiaryConsumableRules.BaitSeconds == 60f, "草籽饵 30 米、60 秒");
        Check(BestiaryConsumableRules.BaitGathers(30f * 30f) && !BestiaryConsumableRules.BaitGathers(30.01f * 30.01f), "30 米来、30.01 米不来");
        for (int i = 0; i < 64; i++)
        {
            float dx, dz;
            BestiaryConsumableRules.BaitSpot(i, out dx, out dz);
            float r = (float)Math.Sqrt(dx * dx + dz * dz);
            Check(r >= BestiaryConsumableRules.BaitSpotMin - 1e-4f && r <= BestiaryConsumableRules.BaitSpotMax + 1e-4f, "围着饵站的半径在 1.2–2.4 米: " + i + " r=" + r);
        }
        float ax, az, bx, bz;
        BestiaryConsumableRules.BaitSpot(0, out ax, out az);
        BestiaryConsumableRules.BaitSpot(1, out bx, out bz);
        Check((ax - bx) * (ax - bx) + (az - bz) * (az - bz) > 0.5f, "相邻两只不叠在一起");

        Check(BestiaryConsumableRules.WardSeconds == 60f, "三件免疫、绝缘贴、蜡烛、烟都是 60 秒");
        Check(BestiaryConsumableRules.WardsOf(BestiaryConsumable.TideMossSalve) == (BestiaryWard.Mud | BestiaryWard.Latch), "潮苔膏：糊泥、吸附");
        Check(BestiaryConsumableRules.WardsOf(BestiaryConsumable.Neutralizer) == BestiaryWard.Poison, "中和剂：酸液与毒雾（毒）");
        Check(BestiaryConsumableRules.WardsOf(BestiaryConsumable.HeatPatch) == (BestiaryWard.Slow | BestiaryWard.Cold), "暖炉贴：减速、寒气");
        Check(BestiaryConsumableRules.WardsOf(BestiaryConsumable.InsulatingPatch) == BestiaryWard.None, "绝缘贴不是免疫类（减半）");
        foreach (BestiaryConsumable k in AllConsumables)
        {
            float secs = BestiaryConsumableRules.SecondsOf(k);
            bool timed = k != BestiaryConsumable.SpikeTrap && k != BestiaryConsumable.Lure && k != BestiaryConsumable.LairToken;
            Check(timed ? secs > 0f : secs == 0f, "计时类有时长、其余为 0: " + k);
        }
        Check(BestiaryConsumableRules.SecondsOf(BestiaryConsumable.LightningStake) == 30f && BestiaryConsumableRules.SecondsOf(BestiaryConsumable.PumicePowder) == 10f,
            "引雷桩 30 秒、浮石粉 10 秒");
    }
}
