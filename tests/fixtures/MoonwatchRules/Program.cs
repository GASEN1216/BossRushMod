using System;
using System.Collections.Generic;
using System.Linq;
using BossRush;

internal static class Program
{
    private static void Check(bool ok, string why)
    {
        if (!ok) throw new Exception(why);
    }

    private static MoonwatchStateTable Parse(string s)
    {
        return new MoonwatchStateTable(BossRushJsonParser.ParseOrNull(s.Replace('\'', '"')));
    }

    private static void Reject(string s)
    {
        try { Parse(s); }
        catch (FormatException) { return; }
        throw new Exception("accepted invalid state: " + s);
    }

    private static void Main()
    {
        const string f = "{'id':'ferry','when':'both','states':[{'id':'near','p':0.6,'default':true},{'id':'far','p':0.4,'tiles':[{'x':0,'z':1}]}]}";
        const string a = "{'id':'flat_01','when':'runtime','default':'standing','states':[{'id':'standing'},{'id':'left'},{'id':'right'}]}";
        string input = "{'groups':[" + f + "," + a + "],'movers':[{'id':'boat','path':'Movers/boat','group':'ferry'}]}";
        var table = Parse(input);
        var ferry = table.Groups["ferry"];
        Check(ferry.Roll(.59).Path == "States/ferry/near" && ferry.Roll(.61).Id == "far", "ferry roll");
        Check(table.Groups["flat_01"].Roll(.99).Id == "standing" && table.Movers.ContainsKey("boat"), "runtime");
        Reject(input.Replace("0.4","0.3"));
        Reject(input.Replace("Movers/boat","Movers/other"));
        Reject(input.Replace("'default':true","'default':false"));
        Reject(input.Replace("'id':'left'","'id':'left','tiles':[{'x':0,'z':1}]"));
        Reject(input.Replace("'id':'right'","'id':'left'"));

        // 每一页都只依赖自己的一组，不因其它区已收齐而提前点亮。
        int[] required = { 15, 240, 3840, 61440, 458752, 524288 };
        for (int flags = 0; flags < (1 << 20); flags++)
        {
            int expected = 0;
            for (int i = 0; i < required.Length; i++)
                if ((flags & required[i]) == required[i]) expected += 1 << i;
            if (MoonwatchRules.Notebook(flags) != expected) throw new Exception("notebook " + flags);
        }
        var first = new MoonwatchFlat();
        var second = new MoonwatchFlat();
        for (int n=0;n<7;n++) Check(!first.Hit(false, 1), "early fall");
        Check(first.Hit(false, -1) && first.Fall == "down_a" && !first.Hit(true, 1), "one fall");
        Check(second.Hit(true, 1) && second.Fall == "down_b", "blast");
        Check(MoonwatchRooms.BeltEnd(34,16)==66 && MoonwatchRooms.BeltEnd(66,16)==0 &&
            MoonwatchRooms.BeltEnd(40,31)==0 && MoonwatchRooms.BeltEnd(92,8)==94, "belt boundaries");
        for(int i=54;i<=68;i++)
        {
            float east, height;
            MoonwatchRooms.Offset(MoonwatchRooms.GuardLayer(i), out east, out height);
            Check(east>=1100 && (i!=62 || height==-8), "new posts");
        }
        string export = Environment.GetEnvironmentVariable("BOSSRUSH_MOONWATCH_PROTOTYPE");
        if (!string.IsNullOrEmpty(export))
        {
            var data = new MoonwatchStateTable(BossRushJsonParser.ParseOrNull(System.IO.File.ReadAllText(export)));
            Check(data.Groups.Count == 63 && data.Movers.Count == 49, "v0.5 state catalogue");
            for (int i=1;i<=12;i++)
            {
                string id = "flat_" + i.ToString("00");
                var group = data.Groups[id];
                Check(group.Baseline.Id == "up" && group.Find("down_a").ChangedCells > 0 &&
                    group.Find("down_b").ChangedCells > 0 && data.Movers[id].GetArray("poses").Count==3, id);
            }
            Check(data.Groups["salvage"].Find("landed") != null && data.Groups["seep"].Find("high") != null,
                "flood and salvage");
        }

        var rolls = Enumerable.Range(0,100);
        Check(rolls.All(n => MoonwatchRules.Roll(true,n) == MoonwatchEvent.Ordinary), "first");
        Check(rolls.GroupBy(n => MoonwatchRules.Roll(false,n)).Select(g=>g.Count()).SequenceEqual(new[]{36,24,20,20}), "events");
        Check(rolls.GroupBy(MoonwatchRules.Voyage).Select(g=>g.Count()).SequenceEqual(new[]{45,28,17,10}), "voyage");
        Check(rolls.GroupBy(MoonwatchRules.Ordinary).Select(g=>g.Count()).SequenceEqual(new[]{51,31,18}), "ordinary");
        var masks = new HashSet<int>();
        for(int p=0;p<6;p++)
        {
            var hits = Enumerable.Range(0,4).Where(i=>MoonwatchRules.RiskRed(p,i));
            Check(hits.Count()==2 && masks.Add(hits.Sum(i=>1<<i)), "risk");
        }
        var signals = new List<int>();
        var winch = new MoonwatchWinch();
        winch.Start();
        winch.Advance(14,true,signals.Add);
        winch.Advance(30,false,signals.Add);
        winch.Advance(30,true,signals.Add);
        Check(!winch.Running && winch.Seconds==14, "left");
        winch.Start();
        winch.Advance(30,true,signals.Add);
        winch.Start();
        Check(winch.Landed && !winch.Running && signals.SequenceEqual(new[]{5,10,15,20,25,30,35,40}), "resume");
        var cursor = new MoonwatchWaypoint();
        int attempts=0;
        Action<int> send = i=>attempts++;
        for(int t=0;t<30;t++) Check(!cursor.Tick(t*.1f,4,1,0,send), "false arrival");
        Check(attempts==2 && cursor.Index==0, "throttle");
        Check(!cursor.Tick(4,0,1,20,send) && !cursor.Tick(23,2,1,20,send) &&
              !cursor.Tick(24,0,1,20,send) && cursor.Tick(44,0,1,20,send) && cursor.Index==1, "dwell");
        var routes = MoonwatchRoutes.Read();
        Check(routes.Count == 11 && routes["convoy"].Points.Length == 36, "convoy");
        Check(routes["herd_e"].Wait.Sum() == 20 && routes["herd_w"].Wait.Sum() == 20, "herd");
        foreach (var route in routes.Values.Where(v => v.Id.StartsWith("squad_")))
        {
            Check(route.Wait.Count(w => w == 35) == 2, "search times");
            var pts = route.Points;
            Check(pts[pts.Length - 1].x == 222 && pts[pts.Length - 1].z == 101, "east tunnel");
            Check(Enumerable.Range(1, pts.Length - 1).Count(n => pts[n].y != pts[n - 1].y) == 2, "stairs");
        }
        string raw = System.IO.File.ReadAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets/Data/MoonwatchRoutes.json"));
        bool invalidRoute = false;
        try { MoonwatchRoutes.Parse(raw.Replace("squad_W3", "lost")); }
        catch (FormatException) { invalidRoute = true; }
        Check(invalidRoute, "missing route rejected");
        Console.WriteLine("PASS MoonwatchRules");
    }
}

namespace UnityEngine
{
    public struct Vector3
    {
        public readonly float x, y, z;
        public Vector3(float a, float b, float c) { x = a; y = b; z = c; }
    }
    public static class Debug
    {
        public static void LogWarning(string text) { throw new Exception(text); }
    }
}
namespace BossRush
{
    internal static class ModBehaviour
    {
        public static string GetModPath() { return AppContext.BaseDirectory; }
    }
}
