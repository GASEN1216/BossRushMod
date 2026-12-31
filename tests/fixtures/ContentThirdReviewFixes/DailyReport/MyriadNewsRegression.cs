using System;
using System.Collections.Generic;
using BossRush;

namespace UnityEngine { static class Random { internal static float value; } }
namespace BossRush
{
    // 地图挂载、槽读取和 NPC 身份由宿主提供。选稿、选句和日报组版直接运行生产代码。
    static class MyriadRaidScene
    {
        internal static bool Enabled = true, Whole = true;
        internal static bool HasAssets() { return Whole; }
    }
    static class BossRushPackIds { internal const string Myriad="myriad-rooms"; }
    static class BossRushPacks
    {
        internal static bool Enabled=true;
        internal static bool IsOn(string id) { return Enabled && id=="myriad-rooms"; }
    }
    static class MyriadRuntimeModule { internal static MyriadPersistence Persistence; }
    class MyriadStoryData { internal bool Arrived, Haunted; internal int Ending, PostRestVisits; }
    class MyriadPersistence
    {
        internal bool Writable = true;
        internal MyriadStoryData State=new MyriadStoryData();
        internal MyriadStoryData Load() { return State; }
    }
    static class GoblinAffinityConfig { internal const string NPC_ID="goblin_dingdang"; }
    static class NurseAffinityConfig { internal const string NPC_ID="nurse_yuzhi"; }
}

partial class Program
{
    static void MyriadNewsRegression()
    {
        Reset(1,7,7,8);
        var p=new MyriadPersistence();
        MyriadRuntimeModule.Persistence=p;
        UnityEngine.Random.value=.1f;
        var speakers=new[]{BestiaryNews.CourierNpcId, GoblinAffinityConfig.NPC_ID, NurseAffinityConfig.NPC_ID,
            "tidegate_zhabo",BestiaryNews.BellkeeperNpcId};
        Check(MyriadNews.TryNpcLine(speakers[0]).Contains("喊开门") && MyriadNews.TryNpcLine(speakers[1])==null,
            "Awen hints before first trip; residents do not recount it yet");
        p.State.Arrived=true;
        var lines=new HashSet<string>();
        foreach(var n in speakers)
        {
            L10n.Chinese=true;
            lines.Add(MyriadNews.TryNpcLine(n));
            L10n.Chinese=false;
            lines.Add(MyriadNews.TryNpcLine(n));
        }
        Check(lines.Count==10 && !lines.Contains(null) && MyriadNews.TryNpcLine("unknown")==null,"five bilingual NPCs");
        p.Writable=false;
        Check(MyriadNews.TryNpcLine(speakers[0])==null,"save barrier suppresses stale NPC dialogue");
        p.Writable=true;
        p.State=new MyriadStoryData();
        Check(MyriadNews.TryNpcLine(speakers[0]).Contains("called out"),"fresh slot restores hint");
        // 挂牌后分三段：当趟只有阿稳犯嘀咕，再回来一趟五个人都不对劲，黄先生站到门边后换一批话。
        p.State.Haunted=p.State.Arrived=true;
        p.State.Ending=1;
        L10n.Chinese=true;
        Check(MyriadNews.TryNpcLine(speakers[0])==MyriadLines.Text("HAUNT.awen_1") && lines.Contains(MyriadNews.TryNpcLine(speakers[1])),
            "first night only Awen notices");
        var hauntedLines=new HashSet<string>();
        for(int stage=1;stage<=2;stage++)
        {
            p.State.PostRestVisits=stage;
            foreach(var n in speakers)
            {
                L10n.Chinese=true;
                hauntedLines.Add(MyriadNews.TryNpcLine(n));
                L10n.Chinese=false;
                hauntedLines.Add(MyriadNews.TryNpcLine(n));
            }
            Check(!hauntedLines.Contains(null) && hauntedLines.Count==(stage==1 ? 10 : 18),"five bilingual haunted NPCs "+stage);
        }
        hauntedLines.IntersectWith(lines);
        Check(hauntedLines.Count==0,"haunted lines stay apart from ordinary ones");
        p.State.Ending=2;
        Check(lines.Contains(MyriadNews.TryNpcLine(speakers[0])),"other endings are not haunted");
        p.State.Ending=1;
        p.State.Haunted=false;
        UnityEngine.Random.value=.99f;
        Check(MyriadNews.TryNpcLine(speakers[0])==null,"ordinary dialogue still plays");
        UnityEngine.Random.value=.1f;
        var cn=new HashSet<string>();
        var en=new HashSet<string>();
        var data=DailyReportPersistence.Current;
        data.HasYesterday=true;
        data.Yesterday=new DailyReportStats();
        for (int day=2;day<300 && cn.Count<6;++day)
        {
            data.DayIndex=day;
            L10n.Chinese=true;
            var actual=DailyReportContent.BuildCurrentIssue();
            MyriadRaidScene.Whole=false;
            var original=DailyReportContent.BuildCurrentIssue();
            MyriadRaidScene.Whole=true;
            if (actual.Headline==original.Headline) continue;
            cn.Add(actual.Headline);
            var again=DailyReportContent.BuildCurrentIssue();
            Check(again.Headline==actual.Headline && again.HeadlineBody==actual.HeadlineBody,"same issue "+day);
            BossRushPacks.Enabled=false;
            Check(DailyReportContent.BuildCurrentIssue().Headline==original.Headline && MyriadNews.TryNpcLine(speakers[0])==null,
                "disabled pack suppresses both hooks "+day);
            BossRushPacks.Enabled=true;
            L10n.Chinese=false;
            var translated=DailyReportContent.BuildCurrentIssue();
            Check(translated.HeadlineBody!=actual.HeadlineBody,"translated story "+day);
            en.Add(translated.Headline);
        }
        Check(cn.Count==6 && en.Count==6,"six distinct bilingual Myriad news stories");
        data.Yesterday=new DailyReportStats{Kills=1,BossKills=1};
        L10n.Chinese=true;
        Check(DailyReportContent.BuildCurrentIssue().HeadlineBody.Contains("首领"),"boss kill outranks local filler");
        MyriadRuntimeModule.Persistence=null;
    }
}
