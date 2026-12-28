using System;
using BossRush;

// 自定义 Boss 的预定击杀时长（Integration/BossSignature/BossKillPaceRules.cs，纯函数）：
// 时长按强度排、伤害爆表也打不进那个秒数、慢慢打的一点不减、一刀带不走、拆成多少发都一样、跑开歇着不算时间。
internal static partial class Program
{
    private static void BossKillPaceTests()
    {
        PaceSeconds();
        PacePass();
        PaceClock();
        PaceLocalBosses();
        PaceFights();
    }

    private static void PaceSeconds()
    {
        float descendant = BossKillPaceRules.SecondsFor(7500f), witch = BossKillPaceRules.SecondsFor(18000f), envoy = StormEnvoyRules.KillSeconds;
        float king = BossKillPaceRules.SecondsFor(22000f, BossKillPaceRules.FinalBoss);
        float mapHead = BossKillPaceRules.SecondsFor(StormBossRules.HeadHealth, BossKillPaceRules.StormHead);
        Console.WriteLine("  最快几秒：岚化 Mod 图具名首领 " + mapHead.ToString("F0") + " 龙裔 " + descendant.ToString("F0") + " 女巫 " + witch.ToString("F0")
            + " 岚使 " + envoy.ToString("F0") + " 龙皇 " + king.ToString("F0") + " 岚君 " + StormLordRules.KillSeconds + "；竞技场 龙裔 " + BossKillPaceRules.SecondsFor(500f).ToString("F0")
            + " 女巫 " + BossKillPaceRules.SecondsFor(1000f).ToString("F0") + " 龙皇 " + BossKillPaceRules.SecondsFor(800f, BossKillPaceRules.FinalBoss).ToString("F0")
            + " 沙老大 " + BossKillPaceRules.SecondsFor(1500f).ToString("F0") + " 花冠 " + BossKillPaceRules.SecondsFor(3000f).ToString("F0") + " 冠军之影 " + BossKillPaceRules.SecondsFor(20000f).ToString("F0"));
        Check(Math.Round(mapHead) == 40 && Math.Round(descendant) == 41 && Math.Round(witch) == 76 && Math.Round(BossKillPaceRules.SecondsFor(20000f)) == 82
            && envoy == 89f && Math.Round(king) == 123, "岚化 Mod 图具名首领和其他自定义 Boss 仍为 40 / 41 / 76 / 82 / 89 / 123 秒");
        Check(BossKillPaceRules.ArenaChampionSeconds == 22f && Math.Round(BossKillPaceRules.SecondsFor(3000f)) == 22, "竞技场最久的两只都是二十二秒");
        Check(StormLordRules.KillSeconds == 180f && StormLordRules.KillSeconds > BossKillPaceRules.Longest, "岚君三分钟，谁也不比它久");
        Check(mapHead < descendant && descendant < witch && witch < envoy && envoy < king && king < StormLordRules.KillSeconds, "这些自定义 Boss 越强打得越久");
        Check(BossKillPaceRules.SecondsFor(15000f) < BossKillPaceRules.SecondsFor(7500f) * 2f, "血翻倍，时长不翻倍");
        Check(BossKillPaceRules.SecondsFor(9e9f, 9f) == BossKillPaceRules.Longest && BossKillPaceRules.SecondsFor(10f) == BossKillPaceRules.Shortest, "两头夹住");
        Check(BossKillPaceRules.SecondsFor(0f) == BossKillPaceRules.Shortest && BossKillPaceRules.SecondsFor(float.NaN) == BossKillPaceRules.Shortest, "血量不合法用最短的");
    }

    private static void PacePass()
    {
        Check(BossKillPaceRules.Pass(0.1f, -0.2f) == 0.1f && BossKillPaceRules.Pass(0.2f, -0.2f) == 0.2f, "落后进度一点不减");
        Check(BossKillPaceRules.Pass(5f, -9f) == BossKillPaceRules.HitShare && BossKillPaceRules.Pass(5f, 0f) < BossKillPaceRules.Burst, "单下最多三成，没落后时连一成五都到不了");
        float last = 1.001f;
        for (int i = 0; i < 15; i++)
        {
            float rate = BossKillPaceRules.Pass(0.0001f, i / 100f) / 0.0001f;
            Check(rate < last && rate > 0f && rate <= 1.001f, "越超前减得越多");
            last = rate;
        }
        Check(BossKillPaceRules.Pass(0.3f, BossKillPaceRules.Burst) == 0f && BossKillPaceRules.Pass(0.3f, 0.5f) == 0f, "到顶就打不动");
        // 一下重的和拆成五十下轻的一样
        foreach (float lead in new[] { -0.1f, 0f, 0.1f })
        {
            float whole = BossKillPaceRules.Pass(0.25f, lead), sum = 0f;
            for (int i = 0; i < 50; i++) sum += BossKillPaceRules.Pass(0.005f, lead + sum);
            Check(Math.Abs(whole - sum) < 1e-3f, "拆开打不占便宜也不吃亏：" + whole + " / " + sum);
        }
        Check(BossKillPaceRules.Pass(0f, 0f) == 0f && BossKillPaceRules.Pass(float.NaN, 0f) == 0f, "没伤害就没伤害");
    }

    private static void PaceClock()
    {
        var clock = new BossKillClock();
        clock.Take(100f, 10000f, 10000f, 20f, 500f);
        Check(clock.Elapsed == 0f && clock.Dealt > 0f, "从第一下打中开始计时");
        clock.Take(100f, 9900f, 10000f, 20f, 504f);
        Check(clock.Elapsed == 4f, "打着的时候照实走");
        clock.Take(100f, 9800f, 10000f, 20f, 900f);
        Check(clock.Elapsed == 4f + BossKillPaceRules.IdleFor(20f), "跑开歇着，表只走一小截");
        clock.Take(100f, 9700f, 10000f, 20f, 100f);
        Check(clock.Elapsed == 4f + BossKillPaceRules.IdleFor(20f), "时间倒着走不算");
        Check(clock.Take(float.PositiveInfinity, 9000f, 10000f, 20f, 901f) == float.PositiveInfinity && clock.Take(50f, 0f, 0f, 20f, 901f) == 50f && clock.Take(50f, 9000f, 10000f, 0f, 901f) == 50f, "不合法的原样放过");
        var bad = new BossKillClock();
        bad.Take(5000f, 10000f, 10000f, 20f, 0f);
        Check(bad.Take(500f, float.NaN, 10000f, 20f, 1f) == 500f, "血量坏成 NaN 时原样放过");
        float after = bad.Take(1f, 0f, 10000f, 20f, 2f);
        Check(after > 0f && after <= 1f && !float.IsNaN(bad.Dealt), "坏过一次不留 NaN：之后的补刀照样打得死 " + after);
        var one = new BossKillClock();
        Check(one.Take(1694f, 800f, 800f, 12f, 0f) < 800f * BossKillPaceRules.HitShare, "断界戟一刀带不走八百血的龙皇");
        // 打在盾上、火伤当场补回去：血没掉，进度也不往前走
        var shield = new BossKillClock();
        for (int i = 0; i < 100; i++) shield.Take(500f, 20000f, 20000f, 30f, 0f);
        Check(shield.Dealt <= 500f / 20000f + 1e-4f && shield.Take(500f, 20000f, 20000f, 30f, 0f) > 420f, "没掉血的那些不算超前");
        var half = new BossKillClock();
        float first = half.Take(1000f, 20000f, 20000f, 30f, 0f);
        half.Take(0.001f, 20000f - first * 0.5f, 20000f, 30f, 0f);
        Check(Math.Abs(half.Dealt - first * 0.5f / 20000f) < 1e-4f, "补回一半就只算一半");
        // 真实回归：龙皇和龙裔的火焰治疗等一帧。两次火伤后接物理，治疗抵达时最后一击已经是物理。
        foreach (float max in new[] { 500f, 800f, 7500f, 22000f })
        {
            var c = new BossKillClock();
            float life = max, seconds = BossKillPaceRules.SecondsFor(max);
            life -= c.Take(35f, life, max, seconds, 1f);
            float fire1 = c.RefundLimit(life, max);
            life -= c.Take(40f, life, max, seconds, 1f);
            float fire2 = c.RefundLimit(life, max);
            float physical = c.Take(20f, life, max, seconds, 1f);
            life -= physical;
            c.Refund(fire2, fire2, max);
            c.Refund(fire1, fire1, max);
            life += fire1 + fire2;
            Check(Math.Abs(c.Dealt * max - physical) < .01f, "两次延迟吸收不能留下假进度，也不能退掉物理命中");
            life -= c.Take(1f, life, max, seconds, 1.1f);
            Check(Math.Abs(c.Dealt * max - (max - life)) < .01f, "下一次物理命中不重复退延迟治疗");
            c.Take(45f, life, max, seconds, 1.2f);
            Check(c.RefundLimit(life, max) == 0f, "被盾全拦时没有第二次抵扣");
            float fire = c.Take(15f, life, max, seconds, 1.3f);
            life -= fire;
            float paid = c.RefundLimit(life, max);
            c.Refund(fire / 4f, paid, max);
            life += fire / 4f;
            life -= c.Take(3f, life, max, seconds, 1.4f);
            Check(Math.Abs(c.Dealt * max - (max - life)) < .01f, "火伤只回四分之一就只退四分之一");
            float real = c.Dealt * max;
            c.Refund(100f, 1f, max);
            Check(Math.Abs(c.Dealt * max - (real - 1f)) < .01f, "额外治疗不能多退本次已记的份额");
        }
        var ally = new BossKillClock();
        ally.Take(1000f, 20000f, 20000f, 30f, 0f);
        ally.Take(0.001f, 5000f, 20000f, 30f, 0f);
        Check(ally.Dealt < 0.051f, "别人打掉的不算在玩家头上");
    }

    /// <summary>每 gap 秒打一下，打 on 秒歇 off 秒，几秒打死。seconds 填负数是不减伤。</summary>
    private static float PaceFight(float life, float hit, float gap, float on, float off, float seconds)
    {
        var clock = new BossKillClock();
        float dealt = 0f;
        for (float t = 0f; t < 600f; t += gap)
        {
            if (off > 0f && t % (on + off) >= on) continue;
            dealt += seconds < 0f ? hit : clock.Take(hit, life - dealt, life, seconds, t);
            if (dealt >= life) return t;
        }
        return 600f;
    }

    private static void PaceLocalBosses()
    {
        float lowHealth = 500f;
        float oldLowSeconds = BossKillPaceRules.SecondsFor(lowHealth, BossKillPaceRules.Lair);
        Check(BossKillPaceRules.LairSecondsFor(lowHealth, false) == oldLowSeconds &&
            BossKillPaceRules.LairSecondsFor(lowHealth, true) == oldLowSeconds, "低血量巢穴主沿用原时长曲线");

        foreach (float health in BestiaryLairRules.HealthByTier)
            Check(BossKillPaceRules.LairSecondsFor(health, false) == 10f, "普通巢穴主各档时长下限封顶 10 秒：" + health);

        float head = StormBossRules.HeadHealth, heavyHead = StormSurgeRules.BossLifeMax;
        float lair = BestiaryLairRules.HealthOf(5, false, 1f);
        float stormLair = BestiaryLairRules.HealthOf(5, true, 1f), heavyStormLair = BestiaryLairRules.HealthOf(5, true, 4f);
        var fights = new[]
        {
            (Name: "原版岚化首领", Health: head, Seconds: BossKillPaceRules.OfficialStormHeadSeconds,
                Expected: 8f, OldStrength: BossKillPaceRules.StormHead),
            (Name: "高血量原版岚化首领", Health: heavyHead, Seconds: BossKillPaceRules.OfficialStormHeadSeconds,
                Expected: 8f, OldStrength: BossKillPaceRules.StormHead),
            (Name: "普通巢穴主", Health: lair, Seconds: BossKillPaceRules.LairSecondsFor(lair, false),
                Expected: 10f, OldStrength: BossKillPaceRules.Lair),
            (Name: "岚化巢穴主", Health: stormLair, Seconds: BossKillPaceRules.LairSecondsFor(stormLair, true),
                Expected: 18f, OldStrength: BossKillPaceRules.Lair),
            (Name: "高血量岚化巢穴主", Health: heavyStormLair, Seconds: BossKillPaceRules.LairSecondsFor(heavyStormLair, true),
                Expected: 18f, OldStrength: BossKillPaceRules.Lair)
        };
        foreach (var fight in fights)
        {
            Check(fight.Seconds == fight.Expected, fight.Name + " 定为 " + fight.Expected + " 秒");
            float oldSeconds = BossKillPaceRules.SecondsFor(fight.Health, fight.OldStrength);
            float current = PaceFight(fight.Health, 1e7f, 0.05f, 600f, 0f, fight.Seconds);
            float old = PaceFight(fight.Health, 1e7f, 0.05f, 600f, 0f, oldSeconds);
            Check(current >= fight.Expected - 0.05f && current <= fight.Expected + 0.5f && current + 2f < old,
                fight.Name + " 同样血量和输出下的击杀时间：" + old.ToString("F2") + " → " + current.ToString("F2"));

            var clock = new BossKillClock();
            float lightHit = fight.Health * 0.01f;
            float first = clock.Take(lightHit, fight.Health, fight.Health, fight.Seconds, 0f);
            float followup = clock.Take(lightHit, fight.Health - first, fight.Health, fight.Seconds, 2f);
            Check(Math.Abs(followup - lightHit) < 0.01f, fight.Name + " 落后进度时伤害全额通过");
        }
    }

    private static void PaceFights()
    {
        // 刀：配满的断界戟每秒四千；枪：满重铸满图腾每秒一千一。真打起来大半时间在躲，枪一半时间能开火。
        var bosses = new[]
        {
            Tuple.Create("竞技场龙裔", 500f, 0f), Tuple.Create("竞技场龙皇", 800f, BossKillPaceRules.SecondsFor(800f, BossKillPaceRules.FinalBoss)), Tuple.Create("沙老大", 1500f, 0f),
            Tuple.Create("竞技场冠军之影", 5000f, BossKillPaceRules.ArenaChampionSeconds), Tuple.Create("终章冠军之影", 8000f, BossKillPaceRules.ArenaChampionSeconds), Tuple.Create("蚀日花冠", 3000f, 0f), Tuple.Create("地图龙裔", 7500f, 0f),
            Tuple.Create("岚化 Mod 图具名首领", StormBossRules.HeadHealth, BossKillPaceRules.SecondsFor(StormBossRules.HeadHealth, BossKillPaceRules.StormHead)),
            Tuple.Create("原版岚化首领", StormBossRules.HeadHealth, BossKillPaceRules.OfficialStormHeadSeconds),
            Tuple.Create("普通巢穴主", BestiaryLairRules.HealthByTier[4], BossKillPaceRules.LairSecondsFor(BestiaryLairRules.HealthByTier[4], false)),
            Tuple.Create("岚化巢穴主", StormBossRules.LairHealth, BossKillPaceRules.LairSecondsFor(StormBossRules.LairHealth, true)),
            Tuple.Create("地图女巫", 18000f, 0f), Tuple.Create("岚使", StormEnvoyRules.Health, StormEnvoyRules.KillSeconds),
            Tuple.Create("地图龙皇", 22000f, BossKillPaceRules.SecondsFor(22000f, BossKillPaceRules.FinalBoss)), Tuple.Create("岚君", StormLordRules.Health, StormLordRules.KillSeconds)
        };
        foreach (var b in bosses)
        {
            float life = b.Item2, set = b.Item3 > 0f ? b.Item3 : BossKillPaceRules.SecondsFor(life);
            float blade = PaceFight(life, 1600f, 0.4f, 600f, 0f, set), bladeFree = PaceFight(life, 1600f, 0.4f, 600f, 0f, -1f);
            float gun = PaceFight(life, 62f, 0.057f, 3f, 3f, set), gunFree = PaceFight(life, 62f, 0.057f, 3f, 3f, -1f);
            float mild = PaceFight(life, 30f, 0.1f, 2f, 2f, set), mildFree = PaceFight(life, 30f, 0.1f, 2f, 2f, -1f);
            Console.WriteLine("  " + b.Item1 + " 血 " + life + "  最快 " + set.ToString("F0") + " 秒 | 断界戟不停砍 " + bladeFree.ToString("F1") + " → " + blade.ToString("F1")
                + " | 毕业枪一半时间开火 " + gunFree.ToString("F1") + " → " + gun.ToString("F1") + " | 普通枪 " + mildFree.ToString("F1") + " → " + mild.ToString("F1"));
            Check(blade >= set - 0.5f && blade <= set * 1.15f, "近战不停砍：不早于定的时长，也不拖太久：" + b.Item1 + " " + blade);
            Check(gun >= gunFree - 0.1f && gun <= Math.Max(gunFree, set) * 1.35f + 4f, "毕业枪边躲边打：" + b.Item1 + " " + gunFree + " → " + gun);
            Check(PaceFight(life, 1e7f, 0.05f, 600f, 0f, set) >= set - 0.5f, "伤害爆表也打不进定的时长：" + b.Item1);
            // 躲一阵打一阵也钻不了空子：歇着的时候表照走，可一下最多三成、超前最多一成五
            foreach (float rest in new[] { 3f, 8f, 20f })
                Check(PaceFight(life, 1e7f, 0.1f, 1f, rest, set) >= Math.Min(set - 0.5f, 600f), "歇着攒进度也快不过去：" + b.Item1 + " " + rest);
            // 打一匣歇一阵：歇够了，每一匣都打实，不白费子弹
            float spent = 0f, left = life, at = 0f;
            var calm = new BossKillClock();
            for (int mag = 0; mag < 40 && left > 0f; mag++, at += set * 0.125f)
                for (int i = 0; i < 41 && left > 0f; i++, at += 0.057f) { spent += 62f; left -= calm.Take(62f, left, life, set, at); }
            Console.WriteLine("    打一匣歇 " + (set * 0.125f).ToString("F0") + " 秒：" + at.ToString("F0") + " 秒，" + (spent / 2542f).ToString("F1") + " 匣，不减伤要 " + (life / 2542f).ToString("F1") + " 匣");
            if (life >= 20000f) Check(spent <= life * 1.25f, "跟着节奏打，子弹不白费：" + b.Item1 + " " + spent);
            float previous = 601f;
            foreach (float dps in new[] { 200f, 400f, 800f, 1600f, 3200f, 6500f })
            {
                float t = PaceFight(life, dps * 0.1f, 0.1f, 600f, 0f, set);
                Check(t <= previous + 0.11f, "伤害越高打得越快：" + b.Item1 + " " + dps);
                previous = t;
            }
        }
    }
}
