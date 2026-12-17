using System;
using System.Collections.Generic;
using BossRush;

// F3 引导 07a–08（槽位、带队、习性、其它官方图）判据的回归；Check、Gz、Bilingual 在 Program.cs。
// 判据在 DebugAndTools/BestiaryTestGuideJudges.cs（Dev 构建），这里只造快照、看 Waiting / Pass / Manual 的分界。
internal static partial class Program
{
    /// <summary>07a–07h：在零号区做、自动判的八项。</summary>
    private static readonly BestiaryGuideStep[] GuideScenarioSteps =
    {
        BestiaryGuideStep.NightFamily, BestiaryGuideStep.WeatherFamily, BestiaryGuideStep.RareRunsAway, BestiaryGuideStep.EliteLeadsPack,
        BestiaryGuideStep.PackRouts, BestiaryGuideStep.Scavenging, BestiaryGuideStep.Hunting, BestiaryGuideStep.CallsForHelp,
    };

    private static void GuideScenarioTests()
    {
        GuideScenarioMapping();
        GuideScenarioPreconditions();
        GuideScenarioCountersIndependent();
        GuideScenarioNightWeather();
        GuideScenarioRare();
        GuideScenarioElite();
        GuideScenarioHabits();
        GuideScenarioOtherBiomes();
    }

    /// <summary>07 系列的起点：零号区、开引导之后进的这一趟、场景已切到这一项、各槽位与习性计数都是 0。</summary>
    private static BestiaryGuideSnapshot GuideScenarioSnapshot(BestiaryGuideStep step)
    {
        BestiaryGuideSnapshot s = Gz();
        s.BiomeId = BestiaryGuideJudges.GroundZeroBiome;
        s.Scenario = BestiaryGuideJudges.ScenarioFor(step);
        s.AtNight = s.Scenario == BestiaryDevScenario.Night;
        s.Weather = s.Scenario == BestiaryDevScenario.Weather ? BestiaryWeather.Wet : BestiaryWeather.Clear;
        s.RareHere = s.Scenario == BestiaryDevScenario.Rare;
        s.Spawned = 2;
        s.Block = BestiarySpawnBlock.Interval;
        return s;
    }

    /// <summary>刚好让这一项自动通过的计数。</summary>
    private static BestiaryGuideSnapshot GuideScenarioSatisfied(BestiaryGuideStep step)
    {
        BestiaryGuideSnapshot s = GuideScenarioSnapshot(step);
        switch (step)
        {
            case BestiaryGuideStep.NightFamily: s.NightSpawned = 1; break;
            case BestiaryGuideStep.WeatherFamily: s.WeatherSpawned = 1; break;
            case BestiaryGuideStep.RareRunsAway: s.RareSpawned = 1; s.RareFlees = 1; s.FleeStarts = 1; break;
            case BestiaryGuideStep.EliteLeadsPack: s.EliteSpawned = 1; s.FollowersSpawned = 2; s.PackFollowing = 2; break;
            case BestiaryGuideStep.PackRouts: s.EliteSpawned = 1; s.FollowersSpawned = 2; s.Routs = 1; break;
            case BestiaryGuideStep.Scavenging: s.Scavenges = 1; break;
            case BestiaryGuideStep.Hunting: s.Hunts = 1; break;
            case BestiaryGuideStep.CallsForHelp: s.NightSpawned = 1; s.Calls = 1; break;
            default: throw new InvalidOperationException("不是 07 系列: " + step);
        }
        return s;
    }

    private static void GuideScenarioExpect(BestiaryGuideStep step, BestiaryGuideSnapshot s, BestiaryGuideState state, string label, string cnHas = null)
    {
        BestiaryGuideVerdict v = BestiaryGuideJudges.Judge(step, s, 0);
        Bilingual(v, step + " " + label);
        Check(v.State == state, label + "（" + step + " 判成 " + v.State + "：" + v.ReasonCn + "）");
        if (cnHas != null) Check(v.ReasonCn.Contains(cnHas), label + "：提示里要有「" + cnHas + "」，实际是「" + v.ReasonCn + "」");
    }

    private static void GuideScenarioMapping()
    {
        var expected = new Dictionary<BestiaryGuideStep, BestiaryDevScenario>
        {
            { BestiaryGuideStep.NightFamily, BestiaryDevScenario.Night },
            { BestiaryGuideStep.CallsForHelp, BestiaryDevScenario.Night },
            { BestiaryGuideStep.WeatherFamily, BestiaryDevScenario.Weather },
            { BestiaryGuideStep.RareRunsAway, BestiaryDevScenario.Rare },
            { BestiaryGuideStep.EliteLeadsPack, BestiaryDevScenario.Elite },
            { BestiaryGuideStep.PackRouts, BestiaryDevScenario.Elite },
        };
        var used = new HashSet<BestiaryDevScenario>();
        foreach (BestiaryGuideStep step in Enum.GetValues(typeof(BestiaryGuideStep)))
        {
            BestiaryDevScenario want;
            if (!expected.TryGetValue(step, out want)) want = BestiaryDevScenario.None;
            BestiaryDevScenario got = BestiaryGuideJudges.ScenarioFor(step);
            Check(got == want, "引导这一项让百兽志按 " + want + " 挑家族: " + step + " 实际 " + got);
            used.Add(got);
        }
        foreach (BestiaryDevScenario scenario in Enum.GetValues(typeof(BestiaryDevScenario)))
            Check(used.Contains(scenario), "每个 Dev 场景都有一项用到: " + scenario);
        Check(BestiaryGuideJudges.ScenarioFor(BestiaryGuideStep.OfficialKept) == BestiaryDevScenario.None
            && BestiaryGuideJudges.ScenarioFor(BestiaryGuideStep.FirstSpawn) == BestiaryDevScenario.None,
            "原有 01a–06 照实际挑家族，不受场景影响");
        Check(BestiaryGuideJudges.GroundZeroBiome == "GroundZero", "零号区的群系 id 与数据表一致");
    }

    private static void GuideScenarioPreconditions()
    {
        foreach (BestiaryGuideStep step in GuideScenarioSteps)
        {
            GuideScenarioExpect(step, GuideScenarioSatisfied(step), BestiaryGuideState.Pass, "计数够了判通过");
            GuideScenarioExpect(step, GuideScenarioSnapshot(step), BestiaryGuideState.Waiting, "计数都是 0 时等，不判通过");

            BestiaryGuideSnapshot s = GuideScenarioSatisfied(step);
            s.RaidOpen = false;
            GuideScenarioExpect(step, s, BestiaryGuideState.Waiting, "百兽志没在刷时等", "零号区");
            s = GuideScenarioSatisfied(step);
            s.OnGroundZero = false; s.BiomeId = "Warehouse";
            GuideScenarioExpect(step, s, BestiaryGuideState.Waiting, "07 系列只在零号区判（别的图的计数不算）", "零号区");
            s = GuideScenarioSatisfied(step);
            s.LootBudget = 12;
            GuideScenarioExpect(step, s, BestiaryGuideState.Waiting, "开引导之前进的那一趟不算（计数按趟记）", "重新出击");
            s = GuideScenarioSatisfied(step);
            s.Scenario = s.Scenario == BestiaryDevScenario.None ? BestiaryDevScenario.Night : BestiaryDevScenario.None;
            GuideScenarioExpect(step, s, BestiaryGuideState.Waiting, "百兽志还没按这一项的场景挑家族时等", "场景");

            BestiaryGuideState pending = BestiaryGuideState.Waiting;
            int polls = 0;
            BestiaryGuideState state = BestiaryGuideJudges.Judge(step, GuideScenarioSatisfied(step), 0).State;
            Check(!BestiaryGuideJudges.Settle(ref pending, ref polls, state) && BestiaryGuideJudges.Settle(ref pending, ref polls, state),
                "自动通过照样防抖两次才记: " + step);
        }
    }

    /// <summary>每一项只靠自己那几个计数通过：拿别的项刚好通过的快照来判，只有呼救的快照（带着夜行刷出数）能让 07a 通过。</summary>
    private static void GuideScenarioCountersIndependent()
    {
        foreach (BestiaryGuideStep step in GuideScenarioSteps)
            foreach (BestiaryGuideStep other in GuideScenarioSteps)
            {
                if (other == step) continue;
                BestiaryGuideSnapshot s = GuideScenarioSatisfied(other);
                s.Scenario = BestiaryGuideJudges.ScenarioFor(step);
                s.AtNight = s.Scenario == BestiaryDevScenario.Night;
                s.Weather = s.Scenario == BestiaryDevScenario.Weather ? BestiaryWeather.Wet : BestiaryWeather.Clear;
                s.RareHere = s.Scenario == BestiaryDevScenario.Rare;
                bool overlap = step == BestiaryGuideStep.NightFamily && other == BestiaryGuideStep.CallsForHelp;
                BestiaryGuideState got = BestiaryGuideJudges.Judge(step, s, 0).State;
                Check(got == (overlap ? BestiaryGuideState.Pass : BestiaryGuideState.Waiting),
                    step + " 不该因为 " + other + " 的计数通过（实际 " + got + "）");
            }
    }

    private static void GuideScenarioNightWeather()
    {
        BestiaryGuideSnapshot s = GuideScenarioSnapshot(BestiaryGuideStep.NightFamily);
        GuideScenarioExpect(BestiaryGuideStep.NightFamily, s, BestiaryGuideState.Waiting, "夜里还没刷出夜行家族：等，并接上这一秒卡在哪", "两只之间");
        s.AtNight = false;
        GuideScenarioExpect(BestiaryGuideStep.NightFamily, s, BestiaryGuideState.Waiting, "百兽志按白天挑时说清夜行家族不出", "白天");
        s.NightSpawned = 1;
        GuideScenarioExpect(BestiaryGuideStep.NightFamily, s, BestiaryGuideState.Pass, "刷出过夜行家族就通过（不看这一秒是不是夜里）");

        s = GuideScenarioSnapshot(BestiaryGuideStep.WeatherFamily);
        s.Block = BestiarySpawnBlock.NoPoint;
        GuideScenarioExpect(BestiaryGuideStep.WeatherFamily, s, BestiaryGuideState.Waiting, "雨雪天户外还没刷出天气家族：等，并接上这一秒卡在哪", "刷点");
        s.Weather = BestiaryWeather.Storm;
        GuideScenarioExpect(BestiaryGuideStep.WeatherFamily, s, BestiaryGuideState.Waiting, "暴风天也算天气家族的天气", "刷点");
        s.Indoor = true;
        GuideScenarioExpect(BestiaryGuideStep.WeatherFamily, s, BestiaryGuideState.Waiting, "在室内时提示到户外去", "户外");
        s.Indoor = false; s.Weather = BestiaryWeather.Clear;
        GuideScenarioExpect(BestiaryGuideStep.WeatherFamily, s, BestiaryGuideState.Waiting, "按晴天挑时说清天气家族不出", "晴天");
        s.Weather = BestiaryWeather.Any;
        GuideScenarioExpect(BestiaryGuideStep.WeatherFamily, s, BestiaryGuideState.Waiting, "没读到天气（不限）也当晴天", "晴天");
        s.Indoor = true; s.WeatherSpawned = 1;
        GuideScenarioExpect(BestiaryGuideStep.WeatherFamily, s, BestiaryGuideState.Pass, "刷出过天气家族就通过（之后进了室内也算）");
    }

    private static void GuideScenarioRare()
    {
        BestiaryGuideSnapshot s = GuideScenarioSnapshot(BestiaryGuideStep.RareRunsAway);
        GuideScenarioExpect(BestiaryGuideStep.RareRunsAway, s, BestiaryGuideState.Waiting, "稀有必在、还没刷出：等，并接上这一秒卡在哪", "两只之间");
        s.RareHere = false;
        GuideScenarioExpect(BestiaryGuideStep.RareRunsAway, s, BestiaryGuideState.Waiting, "稀有家族不在这一趟：不判结论，告诉 owner 一直这样就记不通过", "- 键");
        s.RareHere = true; s.RareSpawned = 1;
        GuideScenarioExpect(BestiaryGuideStep.RareRunsAway, s, BestiaryGuideState.Waiting, "稀有刷出来了还没逃：提示走近它", "走近");
        s.FleeStarts = 3;
        GuideScenarioExpect(BestiaryGuideStep.RareRunsAway, s, BestiaryGuideState.Waiting, "别的家族血少逃跑不算稀有见人就逃", "走近");
        s.RareFlees = 1;
        GuideScenarioExpect(BestiaryGuideStep.RareRunsAway, s, BestiaryGuideState.Pass, "稀有见人逃了一次判通过");
    }

    private static void GuideScenarioElite()
    {
        BestiaryGuideStep lead = BestiaryGuideStep.EliteLeadsPack, rout = BestiaryGuideStep.PackRouts;
        BestiaryGuideSnapshot s = GuideScenarioSnapshot(lead);
        GuideScenarioExpect(lead, s, BestiaryGuideState.Waiting, "带队：还没刷出精英时等，并接上这一秒卡在哪", "两只之间");
        s.EliteSpawned = 1;
        GuideScenarioExpect(lead, s, BestiaryGuideState.Waiting, "带队：领队到了、手下还没刷出时等", "手下");
        s.FollowersSpawned = 3;
        GuideScenarioExpect(lead, s, BestiaryGuideState.Waiting, "带队：手下刷出来了但没有跟着领队走的，不判通过", "领队");
        s.PackFollowing = 1;
        GuideScenarioExpect(lead, s, BestiaryGuideState.Pass, "带队：精英、手下、跟着走的都有判通过");
        s.EliteSpawned = 0;
        GuideScenarioExpect(lead, s, BestiaryGuideState.Waiting, "带队：没有刷出精英时，手下计数不能单独判通过");
        s.EliteSpawned = 1; s.FollowersSpawned = 0;
        GuideScenarioExpect(lead, s, BestiaryGuideState.Waiting, "带队：手下一只没刷出时，跟着走的计数不能单独判通过");

        s = GuideScenarioSnapshot(rout);
        GuideScenarioExpect(rout, s, BestiaryGuideState.Waiting, "溃散：还没刷出精英时等", "两只之间");
        s.EliteSpawned = 1;
        GuideScenarioExpect(rout, s, BestiaryGuideState.Waiting, "溃散：手下没到时先别打领队", "手下");
        s.FollowersSpawned = 2; s.PackFollowing = 2;
        GuideScenarioExpect(rout, s, BestiaryGuideState.Waiting, "溃散：手下跟着领队时提示先打领队", "先打倒领队");
        s.Routs = 1;
        GuideScenarioExpect(rout, s, BestiaryGuideState.Pass, "溃散：领队倒下后手下溃散一次判通过");
    }

    private static void GuideScenarioHabits()
    {
        BestiaryGuideSnapshot s = GuideScenarioSnapshot(BestiaryGuideStep.Scavenging);
        GuideScenarioExpect(BestiaryGuideStep.Scavenging, s, BestiaryGuideState.Waiting, "拾尸：提示打倒一只后在尸体旁边等", "尸体");
        s.Dead = 4;
        GuideScenarioExpect(BestiaryGuideStep.Scavenging, s, BestiaryGuideState.Waiting, "拾尸：打倒了不等于有家族怪去翻", "尸体");
        s.Scavenges = 1;
        GuideScenarioExpect(BestiaryGuideStep.Scavenging, s, BestiaryGuideState.Pass, "拾尸：去新尸体那里翻一次判通过");

        s = GuideScenarioSnapshot(BestiaryGuideStep.Hunting);
        GuideScenarioExpect(BestiaryGuideStep.Hunting, s, BestiaryGuideState.Waiting, "捕猎：没下手时等，提示写出已刷出几只", "2 只");
        s.Hunts = 1;
        GuideScenarioExpect(BestiaryGuideStep.Hunting, s, BestiaryGuideState.Pass, "捕猎：对猎物下手一次判通过");

        s = GuideScenarioSnapshot(BestiaryGuideStep.CallsForHelp);
        GuideScenarioExpect(BestiaryGuideStep.CallsForHelp, s, BestiaryGuideState.Waiting, "呼救：还没刷出会呼救的夜行家族时等，并接上这一秒卡在哪", "两只之间");
        s.NightSpawned = 2;
        GuideScenarioExpect(BestiaryGuideStep.CallsForHelp, s, BestiaryGuideState.Waiting, "呼救：夜行家族在场时提示打它一下", "打它一下");
        s.Calls = 1;
        GuideScenarioExpect(BestiaryGuideStep.CallsForHelp, s, BestiaryGuideState.Pass, "呼救：喊了一次同伴判通过");
    }

    private static void GuideScenarioOtherBiomes()
    {
        BestiaryGuideSnapshot s = Gz();
        s.BiomeId = "Warehouse"; s.OnGroundZero = false; s.Spawned = 1;
        Check(BestiaryGuideJudges.OtherBiomeSpawned(s), "零号区以外的群系刷出过就算见到");
        s.Spawned = 0;
        Check(!BestiaryGuideJudges.OtherBiomeSpawned(s), "别的图还没刷出来不算");
        s.Spawned = 1; s.RaidOpen = false;
        Check(!BestiaryGuideJudges.OtherBiomeSpawned(s), "百兽志没在这张图建立不算");
        s.RaidOpen = true; s.BiomeId = null;
        Check(!BestiaryGuideJudges.OtherBiomeSpawned(s), "读不到群系 id 不算");
        s.BiomeId = string.Empty;
        Check(!BestiaryGuideJudges.OtherBiomeSpawned(s), "空群系 id 不算");
        s = Gz(); s.BiomeId = BestiaryGuideJudges.GroundZeroBiome; s.Spawned = 5;
        Check(!BestiaryGuideJudges.OtherBiomeSpawned(s), "零号区刷出来的不算别的图");

        BestiaryGuideStep other = BestiaryGuideStep.OtherBiomes;
        s = Gz(); s.BiomeId = BestiaryGuideJudges.GroundZeroBiome; s.Spawned = 5;
        GuideScenarioExpect(other, s, BestiaryGuideState.Waiting, "别的图：还在零号区时提示去哪几张图", "仓库区");
        s = new BestiaryGuideSnapshot();
        GuideScenarioExpect(other, s, BestiaryGuideState.Waiting, "别的图：在基地时提示去哪几张图", "仓库区");
        s = Gz(); s.OnGroundZero = false; s.BiomeId = "Farm"; s.Block = BestiarySpawnBlock.NoPoint;
        GuideScenarioExpect(other, s, BestiaryGuideState.Waiting, "别的图：到了别的图、还没刷出来时等，并接上这一秒卡在哪", "刷点");
        s.Spawned = 2; s.OtherBiomesSeen = 1;
        GuideScenarioExpect(other, s, BestiaryGuideState.Manual, "别的图：见到了就请 owner 看名字与模样，不自动判通过", "1 张");
        s.LootBudget = 12; s.Scenario = BestiaryDevScenario.Night;
        GuideScenarioExpect(other, s, BestiaryGuideState.Manual, "别的图：不看掉落预算与场景（只看引导开着时见没见过）");
        s = new BestiaryGuideSnapshot { OtherBiomesSeen = 2 };
        GuideScenarioExpect(other, s, BestiaryGuideState.Manual, "别的图：回到基地也还能按键记", "2 张");
        BestiaryGuideState pending = BestiaryGuideState.Waiting;
        int polls = 0;
        Check(!BestiaryGuideJudges.Settle(ref pending, ref polls, BestiaryGuideJudges.Judge(other, s, 0).State)
            && !BestiaryGuideJudges.Settle(ref pending, ref polls, BestiaryGuideJudges.Judge(other, s, 0).State), "别的图：要人看的判定不会被自动记");
    }
}
