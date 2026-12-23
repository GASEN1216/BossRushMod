using System;
using BossRush;

// 岚化 Boss 的新招、必杀与断招（Integration/BossSignature/Storm/StormBossRules.cs，纯函数）：
// 三下打死中等装备、断招方位与掉哪一件、克制表、每个必杀都留得出一条活路、普通招都有够看清的前摇。
internal static partial class Program
{
    private static readonly string[] StormLairFamilies =
    {
        "gz_lair_rustslime", "wh_lair_stackworm", "ls_lair_coalgolem", "fm_lair_haystack", "tg_lair_mudeel",
        "jl_lair_vat", "ta_lair_iceworm", "sz_lair_thundercloud", "si_lair_floatstone"
    };

    private static void StormBossTests()
    {
        StormBossNumbers();
        StormBreakSites();
        StormCounters();
        StormWindups();
        StormUltimateEscapes();
        StormSweeps();
    }

    private static void StormBossNumbers()
    {
        // 中等装备：承伤 0.8，6 级甲对过甲 0.25 的招式剩四分之一，47 血
        float hit = StormBossRules.Damage * 0.8f * 0.25f;
        Check(Math.Ceiling(47f / hit) == 3, "普通招三下打死中等装备，现在一下 " + hit);
        Check(StormBossRules.LairHealth == 10000f && StormBossRules.HeadHealth == 7750f, "巢穴主 10000、官方首领 7750");
        Check(StormBossRules.DamageScale(1f) == 1f && StormBossRules.DamageScale(0f) == 0.5f && StormBossRules.DamageScale(9f) == 1f
            && StormBossRules.DamageScale(float.NaN) >= 0.5f, "强度旋钮 0 时新招一半疼，超出夹回");
        Check(StormBossRules.UltimateLife == 0.5f && StormBossRules.BreakDamage == 750f && StormBossRules.BreakSeconds == 3f && StormBossRules.CounterFactor == 2f,
            "半血开必杀；750 伤害断招、倒三秒、克制的枪只要一半");
    }

    private static void StormBreakSites()
    {
        for (int turn = 0; turn < 360; turn += 15)
        {
            double f = turn * Math.PI / 180.0;
            int front = 0, side = 0, back = 0;
            for (int a = 0; a < 360; a++)
            {
                double d = (turn + a) * Math.PI / 180.0;
                StormBossSite at = StormBossRules.SiteOf((float)Math.Sin(f), (float)Math.Cos(f), (float)Math.Sin(d) * 5f, (float)Math.Cos(d) * 5f);
                int off = Math.Min(a, 360 - a);
                if (off < 54) Check(at == StormBossSite.Front, "正前方算身前");
                if (off > 56 && off < 119) Check(at == StormBossSite.Side, "两侧算身侧");
                if (off > 121) Check(at == StormBossSite.Back, "背后算脑后");
                if (at == StormBossSite.Front) front++; else if (at == StormBossSite.Side) side++; else back++;
            }
            Check(front >= 100 && side >= 100 && back >= 100, "三面都站得住人");
        }
        Check(StormBossRules.GearSlotOf(StormBossSite.Front) == BestiaryItemIds.GearWeapon && StormBossRules.GearSlotOf(StormBossSite.Side) == BestiaryItemIds.GearArmor
            && StormBossRules.GearSlotOf(StormBossSite.Back) == BestiaryItemIds.GearHead, "身前是枪、身侧是甲、脑后是头盔");
        // 打死后随机掉一件：没偏向时机会一样，最后打中的那一处占三份
        Check(PrizeShare(3, 0, 0) == 200 && PrizeShare(3, 0, 1) == 200 && PrizeShare(3, 0, 2) == 200, "不知道打在哪，三件机会一样");
        for (int slot = 0; slot < 3; slot++)
            for (int other = 0; other < 3; other++)
                Check(PrizeShare(3, 1 << slot, other) == (slot == other ? 360 : 120), "最后打的那一面六成，另外两件各两成");
        Check(StormBossRules.PickPrize(3, 0, 0f) == 0 && StormBossRules.PickPrize(3, 0, 1f) == 2 && StormBossRules.PickPrize(4, 12, 1f) == 3, "掷到两头也落在表里");
        // 贴着 4.5 米绕圈跑（6 米每秒），侧面和背后都绕得到；它冲起来时转得快
        Check(StormOrbit(4.5f, 6f, StormBossRules.TurnRate(0f), 57f) < 1.6f && StormOrbit(4.5f, 6f, StormBossRules.TurnRate(0f), 121f) < 3.2f, "站着出招时绕得到侧面和背后");
        Check(StormOrbit(3.5f, 6f, StormBossRules.HeadTurn, 57f) < 1.2f, "贴近了绕得到岚化首领侧面");
        Check(StormBossRules.TurnRate(8f) >= 360f && StormBossRules.RestTurn >= 180f, "冲起来跟着跑的方向走");
        for (int broken = 0; broken < 8; broken++)
            for (int r = 0; r <= 100; r++)
            {
                int site = (int)StormBossRules.NextSite(broken, r / 100f);
                Check(site >= 0 && site < 3 && (broken == 7 || (broken & 1 << site) == 0), "先亮没断过的那一处");
            }
    }

    /// <summary>600 个等分点里有几个掷出第 want 件。</summary>
    private static int PrizeShare(int count, int favored, int want)
    {
        int n = 0;
        for (int i = 0; i < 600; i++) if (StormBossRules.PickPrize(count, favored, (i + 0.5f) / 600f) == want) n++;
        return n;
    }

    /// <summary>人绕着它跑、它跟着慢慢转：几秒以后人站到偏离正面 off 度的地方（到不了为 99）。</summary>
    private static float StormOrbit(float radius, float speed, float turn, float off)
    {
        float net = speed / radius * 180f / (float)Math.PI - turn;
        return net > 1f ? off / net : 99f;
    }

    private static void StormCounters()
    {
        int seen = 0;
        for (int i = 0; i < StormLairFamilies.Length; i++)
        {
            string family = StormLairFamilies[i];
            int own = BestiaryItemIds.BiomeIndex(family.Substring(0, 2)), counter = StormBossRules.CounterBiomeOf(family);
            Check(counter >= 0 && counter != own && own >= 0, family + " 怕的是别的图的枪");
            Check((seen & 1 << counter) == 0, "每把枪只克一只");
            seen |= 1 << counter;
            Check(StormBossRules.Counters(family, BestiaryItemIds.Gear(counter, BestiaryItemIds.GearWeapon, false))
                && StormBossRules.Counters(family, BestiaryItemIds.Gear(counter, BestiaryItemIds.GearWeapon, true))
                && !StormBossRules.Counters(family, BestiaryItemIds.Gear(own, BestiaryItemIds.GearWeapon, true)) && !StormBossRules.Counters(family, 0), family + " 基础版和岚染版都克，别的不算");
        }
        Check(seen == 511, "九把枪都用得上");
        Check(StormBossRules.CounterBiomeOf("nobody") == -1 && !StormBossRules.Counters("nobody", 500400), "不认识的家族没有克制");
    }

    private static void StormWindups()
    {
        foreach (float w in new[] { StormBossRules.RollWindup, StormBossRules.CoilWindup, StormBossRules.StrideWindups[0], StormBossRules.BaleWindup, StormBossRules.ChaffWindup,
            StormBossRules.BiteWarns[0], StormBossRules.SpawnWindup, StormBossRules.RidgeWindup, StormBossRules.SwapWindup, StormBossRules.StompWindup })
            Check(w >= 0.5f && w <= 0.9f, "普通招前摇 0.5–0.9 秒：" + w);
        Check(StormBossRules.StrideWindups[2] > StormBossRules.StrideWindups[1] + 0.25f && StormBossRules.BiteWarns[2] > StormBossRules.BiteWarns[1] + 0.25f
            && StormBossRules.CurtainDrums[2] - StormBossRules.CurtainDrums[1] > StormBossRules.CurtainDrums[1] - StormBossRules.CurtainDrums[0] + 0.25f, "三连的最后一下顿半拍");
        int n = 5;
        Check(StormBossRules.CrateAt(n - 1, n) - StormBossRules.CrateAt(n - 2, n) > StormBossRules.CrateAt(1, n) - StormBossRules.CrateAt(0, n) + 0.3f, "散架的最后一箱顿半拍");
        foreach (float w in new[] { StormBossRules.FlatSpread + StormBossRules.FlatHold, StormBossRules.TowerRise, StormBossRules.StokePull + StormBossRules.StokeHush, StormBossRules.BlazeRise,
            StormBossRules.EbbDrain + StormBossRules.EbbHush, StormBossRules.RuptureCracks * StormBossRules.RuptureStep + StormBossRules.RuptureHush, StormBossRules.SlabCrack,
            StormBossRules.CurtainDrums[2], StormBossRules.HangRise + StormBossRules.HangHush, StormBossRules.FunnelSink + StormBossRules.FunnelHush })
            Check(w >= 1f && w <= 2f, "必杀先给看清的时间：" + w);
    }

    private static void StormUltimateEscapes()
    {
        // 拍扁：摊满停住，收回来的前沿单调往里
        Check(Math.Abs(StormBossRules.FlatSize(StormBossRules.FlatSpread) - StormBossRules.FlatRadius) < 0.01f && StormBossRules.FlatFront(0f) == StormBossRules.FlatRadius
            && StormBossRules.FlatFront(StormBossRules.FlatSnap) == 0f, "摊满八米、收回到中心");
        for (float t = 0f; t < 0.3f; t += 0.01f) Check(StormBossRules.FlatFront(t + 0.01f) <= StormBossRules.FlatFront(t), "前沿只往里收");
        Check(StormBossRules.ClosingRingHits(6f, 5f, 5.4f) && !StormBossRules.ClosingRingHits(6f, 5f, 6.6f) && !StormBossRules.ClosingRingHits(6f, 5f, 4.4f), "收圈只打前沿扫过的人");

        // 燎原：缺口比人宽得多，圈收得完
        float gap = 2f * (float)Math.Sin(StormBossRules.BlazeGapHalf * Math.PI / 180.0) * StormBossRules.BlazeRadius;
        Check(gap > StormBossRules.Body * 6f, "火圈缺口过得去人：" + gap);
        Check(StormBossRules.BlazeFront(0f) == StormBossRules.BlazeRadius && StormBossRules.BlazeFront(StormBossRules.BlazeRise + StormBossRules.BlazeClose) < 0.01f, "火圈先站住再收到底");

        // 塌冰：三拍都有，相邻两格不同拍，最后一拍多顿一会儿
        for (int turn = 0; turn < 3; turn++)
        {
            int[] count = new int[StormBossRules.SlabBeats];
            for (int x = -4; x <= 4; x++)
                for (int z = -4; z <= 4; z++)
                {
                    int beat = StormBossRules.SlabBeat(x, z, turn);
                    if (beat < 0) continue;
                    count[beat]++;
                    int right = StormBossRules.SlabBeat(x + 1, z, turn), up = StormBossRules.SlabBeat(x, z + 1, turn);
                    Check(right != beat && up != beat, "相邻两格不同时塌");
                }
            Check(count[0] >= 5 && count[1] >= 5 && count[2] >= 5, "三拍都塌得到");
        }
        Check(StormBossRules.SlabBeat(9, 0, 0) == -1, "圈外不塌");
        Check(StormBossRules.SlabFallAt(2) - StormBossRules.SlabFallAt(1) > StormBossRules.SlabFallAt(1) - StormBossRules.SlabFallAt(0) + 0.2f, "最后一拍顿一下");

        // 悬山：第一块在头上；任意转角、散列下都站得下人，而且从头顶那块底下走得到最近的空处
        Random random = new Random(3);
        float reach = StormBossRules.HangRadius + StormBossRules.Body;
        for (int round = 0; round < 200; round++)
        {
            int salt = random.Next();
            float turn = (float)random.NextDouble() * 360f;
            Func<int, float> jitter = i => (float)new Random(unchecked(salt + i * 7919)).NextDouble();
            float[] xs = new float[StormBossRules.HangStones], zs = new float[StormBossRules.HangStones];
            for (int i = 0; i < xs.Length; i++) StormBossRules.HangStone(i, turn, jitter, out xs[i], out zs[i]);
            Check(xs[0] == 0f && zs[0] == 0f, "第一块就在你头上");
            bool safe = false;
            for (int a = 0; a < 72 && !safe; a++)
                for (float r = reach; r < 4.2f && !safe; r += 0.1f)
                {
                    float px = (float)Math.Sin(a * Math.PI / 36.0) * r, pz = (float)Math.Cos(a * Math.PI / 36.0) * r;
                    bool clear = true;
                    for (int i = 0; i < xs.Length && clear; i++) clear = (px - xs[i]) * (px - xs[i]) + (pz - zs[i]) * (pz - zs[i]) > reach * reach;
                    safe = clear;
                }
            Check(safe, "四米内有站得下人的空处");
        }

        // 流沙葬：被拖着也跑得出当中那一圈
        double at = 0.5, dt = 0.02;
        for (double t = 0; t < StormBossRules.FunnelSink; t += dt)
        {
            double k = t / StormBossRules.FunnelSink, own = 5.6 * (1.0 - 0.38 * k), pull = StormBossRules.FunnelPull * (0.35 + 0.65 * k);
            at += (own - pull) * dt;
        }
        at += 5.6 * StormBossRules.FunnelHush;
        Check(at > StormBossRules.FunnelBurst + StormBossRules.Body, "一开始就往外跑能出圈：" + at.ToString("0.0"));
        Check(at < StormBossRules.FunnelRadius, "站着不动或跑晚了出不去");
    }

    private static void StormSweeps()
    {
        for (int i = 1; i < StormBossRules.GaleHalf.Length; i++) Check(StormBossRules.GaleHalf[i] > StormBossRules.GaleHalf[i - 1] + 0.5f, "风刃一道比一道宽");
        Check(StormBossRules.GaleGaps.Length == StormBossRules.GaleHalf.Length && StormBossRules.GaleGaps[1] > StormBossRules.GaleGaps[0] + 0.2f, "最宽的第三道慢半拍");
        // 风刃：不管帧率多高多低，站在路上的都扫得到，站在旁边的扫不到
        foreach (float dt in new[] { 0.004f, 0.016f, 0.05f })
            for (float along = 1.5f; along < StormBossRules.GaleReach; along += 0.7f)
            {
                bool inLane = false, beside = false;
                for (float f = 0.9f; f < StormBossRules.GaleReach; f += StormBossRules.GaleSpeed * dt)
                {
                    float next = Math.Min(StormBossRules.GaleReach, f + StormBossRules.GaleSpeed * dt);
                    inLane |= StormBossRules.SweepHits(f, next, along, 0.6f, StormBossRules.GaleHalf[0], StormBossRules.GaleThick);
                    beside |= StormBossRules.SweepHits(f, next, along, StormBossRules.GaleHalf[2] + 0.4f, StormBossRules.GaleHalf[2], StormBossRules.GaleThick);
                }
                Check(inLane && !beside, "风刃扫得到路上的、扫不到旁边的");
            }
        Check(StormBossRules.LaneHits(0f, 0f, 0f, 1f, 8f, 1.35f, 0f, 4f) && !StormBossRules.LaneHits(0f, 0f, 0f, 1f, 8f, 1.35f, 2f, 4f)
            && !StormBossRules.LaneHits(0f, 0f, 0f, 1f, 8f, 1.35f, 0f, 9f), "滚过去只压那一条");
        Check(StormBossRules.RollLength(1f) == StormBossRules.RollMin && StormBossRules.RollLength(50f) == StormBossRules.RollMax, "滚多远有上下限");
        Check(StormBossRules.CoilWallHits(StormBossRules.CoilRadius, 40f, 0f, 1f, 90f) && !StormBossRules.CoilWallHits(StormBossRules.CoilRadius, 200f, 0f, 1f, 90f)
            && StormBossRules.CoilWallHits(StormBossRules.CoilRadius, 320f, 0f, -1f, 90f), "盘绕只有围上的那一段会疼");
        Check(StormBossRules.AngleGap(350f, 10f) == 20f && StormBossRules.AngleGap(-170f, 170f) == 20f, "角度差过零点");
        Check(Math.Abs(StormBossRules.Bearing(1f, 0f) - 90f) < 1e-3f && Math.Abs(StormBossRules.Bearing(0f, -1f)) - 180f < 1e-3f, "方位角顺时针");
    }
}
