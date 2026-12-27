using System;
using System.Collections.Generic;
using BossRush;

internal static class Program
{
    private static int failed;

    private static void Check(bool ok, string what)
    {
        if (ok) return;
        failed++;
        Console.WriteLine("FAIL " + what);
    }

    private static string Play(params string[] acts)
    {
        var said = new List<string>();
        var visit = new HollowVisit(() => said.Add("记到访"), () => said.Add("到了"), () => said.Add("没去成"));
        foreach (string act in acts)
            if (act == "站进厅里") visit.Arrive();
            else visit.End(act);
        return string.Join(",", said);
    }

    private static void Visits()
    {
        // 缺一个文件：搭到一半抛出，会话以 build_failed 收场，人没站进去过。
        Check(Play(HollowVisit.BuildFailed) == "没去成", "缺文件时不记到访、不说到了，只说没去成：" + Play(HollowVisit.BuildFailed));
        Check(Play("站进厅里", "left") == "记到访,到了", "正常来回：" + Play("站进厅里", "left"));
        Check(Play("站进厅里", "out_of_bounds") == "记到访,到了", "走出界也算去过");
        Check(Play("scene_loading") == "", "还黑着就切图：不记也不说");
        Check(Play("player_dead") == "", "还黑着就倒下：不记也不说");
        Check(Play("站进厅里", "站进厅里", "left", "left") == "记到访,到了", "各只算一次");
        Check(Play(HollowVisit.BuildFailed, "站进厅里") == "没去成", "收场以后不再补记到访");
        new HollowVisit(null, null, null).End(HollowVisit.BuildFailed);

        // 记到访那一下万一抛了（会话里由 Safe 接住），人也还是站进去过：回来照说，也不再记第二回。
        int tries = 0;
        var back = new List<string>();
        var torn = new HollowVisit(() => { tries++; throw new InvalidOperationException("坏了"); }, () => back.Add("到了"), () => back.Add("没去成"));
        for (int i = 0; i < 2; i++) try { torn.Arrive(); } catch (InvalidOperationException) { }
        torn.End("left");
        Check(tries == 1 && string.Join(",", back) == "到了", "记到访那一下抛了，人也还是去过：记了 " + tries + " 回，" + string.Join(",", back));
    }

    private static void Steps()
    {
        var ran = new List<string>();
        var told = new List<string>();
        bool broken = true;
        var steps = new HollowSteps(new[] { "甲", "乙", "丙" }, new Action[]
        {
            () => ran.Add("甲"),
            () => { ran.Add("乙"); if (broken) throw new InvalidOperationException("坏了"); },
            () => ran.Add("丙")
        }, (name, e) => told.Add(name + e.Message));
        for (int frame = 0; frame < 3; frame++) for (int i = 0; i < 3; i++) steps.Run(i);
        Check(string.Join("", ran) == "甲乙丙甲丙甲丙", "乙抛了以后只停乙，甲丙照跑：" + string.Join("", ran));
        Check(told.Count == 1 && told[0] == "乙坏了", "只记一次：" + string.Join("|", told));
        Check(steps.Halted(1) && !steps.Halted(0) && !steps.Halted(2), "停的是乙");
        broken = false;
        Check(!steps.Run(1) && steps.Run(0), "停了的那段返回 false，好的返回 true");
        bool caught = false;
        try { new HollowSteps(new[] { "甲" }, new Action[0], null); }
        catch (ArgumentException) { caught = true; }
        Check(caught, "名字和步骤个数对不上要当场抛");
    }

    private static void Voices()
    {
        var voice = new HollowVoice();
        Check(voice.Quiet(0f), "一开始没人说话");
        voice.Speak(10f, 5f);
        Check(!voice.Quiet(14.9f) && voice.Quiet(15f), "说五秒就占五秒");
        voice.Speak(11f, 1f);
        Check(!voice.Quiet(14.9f), "短的一句不会把长的那句截短");

        // 气泡没有准点：没收就一直算在说，叠着两句要两句都收，收了再留半秒淡出。
        var line = new HollowVoice();
        line.Begin();
        Check(line.Talking && !line.Quiet(999f), "气泡没收，过多久都算在说");
        line.Begin();
        line.End(10f);
        Check(line.Talking && !line.Quiet(999f), "前一句收了，后一句还挂着");
        line.End(20f);
        Check(!line.Talking && !line.Quiet(20.4f) && line.Quiet(20.5f), "都收了再留半秒淡出");
        line.Speak(30f, 5f);
        line.Begin();
        line.End(31f);
        Check(!line.Quiet(34.9f) && line.Quiet(35f), "说得比说好的快，还是占满说好的那几秒");

        // 走进一处：横幅先出，他等横幅完；他正说着时你走进去，横幅等他完。逐 0.1 秒走一遍，两样从不同时在。
        // 气泡平常六秒收，机器慢时拖到九秒。
        foreach (float bubble in new[] { 6f, 9f })
            foreach (float enterAt in new[] { 0.5f, 2f, 7f })
                foreach (float remarkAt in new[] { 0f, 0.3f, 0.6f, 3f, 8f })
                {
                    var one = new HollowVoice();
                    float bannerFrom = -1f, bubbleFrom = -1f;
                    const float banner = 5.2f;
                    for (int k = 0; k < 400; k++)
                    {
                        float now = k * 0.1f;
                        bool inside = now >= enterAt, named = bannerFrom >= 0f;
                        if (one.Talking && now >= bubbleFrom + bubble) one.End(now);
                        if (bubbleFrom < 0f && now >= remarkAt && one.Quiet(now) && (named || !inside)) { bubbleFrom = now; one.Begin(); }
                        if (!named && inside && one.Quiet(now)) { bannerFrom = now; one.Speak(now, banner); }
                    }
                    Check(bannerFrom >= 0f && bubbleFrom >= 0f, "两样都得出来");
                    Check(bubbleFrom >= bannerFrom + banner || bannerFrom >= bubbleFrom + bubble, "两样撞在一起了：" + bannerFrom + " / " + bubbleFrom);
                }
    }

    private static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;    // 回归入口按 UTF-8 读，不设的话转红时断言名是乱码
        Visits();
        Steps();
        Voices();
        Console.WriteLine(failed == 0 ? "BEAST_HOLLOW_RULES_PASS" : "BEAST_HOLLOW_RULES_FAIL " + failed);
        return failed == 0 ? 0 : 1;
    }
}
