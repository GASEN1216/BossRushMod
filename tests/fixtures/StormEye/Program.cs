using System;
using System.Collections.Generic;
using BossRush;

internal static class Program
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
    public static void Main()
    {
        var days = new Dictionary<string, int>();
        for (int day = 1; day <= 1400; day++)
        {
            string id = StormEyeRules.Today(day);
            Check(id != StormEyeRules.Today(day + 1), "same place on consecutive days");
            days.TryGetValue(id, out int n);
            days[id] = n + 1;
        }
        Check(days.Count == 10, "missing map");
        foreach (string id in new[]{"LastShift","Tidegate","SkyIsland","Moonwatch"})
            Check(days[id] == 200, "incorrect frequency " + id);
        days.Clear();
        for (int day = 1; day <= 1600; day++)
        {
            string id = StormEyeRules.Today(day, true);
            Check(id != StormEyeRules.Today(day + 1, true), "consecutive storm including rooftop");
            days.TryGetValue(id, out int n);
            days[id] = n + 1;
        }
        Check(days.Count == 11, "missing enabled map");
        foreach (string id in new[]{"LastShift","Tidegate","SkyIsland","Moonwatch","Myriad"})
            Check(days[id] == 200, "incorrect enabled frequency " + id);
        foreach (string id in new[]{"GroundZero","Warehouse","Farm","JLab","StormZone","TestArea37"})
            Check(days[id] == 100, "incorrect official frequency " + id);
        foreach (float life in new[]{StormEyeRules.ClearSeconds,StormEyeRules.RainSeconds})
        {
            float before = -1;
            for (int frame = 0; frame < life * 20; frame++)
            {
                int index = StormEyeRules.Segment(frame / 20f, life, out float part);
                Check(index >= 0 && index <= 3 && part >= 0 && part <= 1, "off route");
                Check(index + part >= before && (frame == 0 || index + part - before < 0.01f), "jump or reversal");
                before = index + part;
            }
            Check(before == 3 && StormEyeRules.Segment(life, life, out _) == -1, "did not disperse");
        }
        for (int seed = -30; seed < 30; seed++)
        {
            // 潮闸镇实测中，固定站覆盖了预选点，导致三、四站都落在同一处巢穴。
            var route = new float[] {0, 4, 50, 0};
            StormEyeRules.Route(route, new float[] {-44, 4, 0, 50, 34, 50}, seed, false, true, true, (a,b) => (a-b)*(a-b));
            Check(new HashSet<float>(route).Count == 4 && route[1] == 4 && route[2] == 50, "duplicate tidegate stop");
            StormEyeRules.Route(route, new float[] {0, 8}, seed, false, false, false, (a,b) => (a-b)*(a-b));
            for(int i=1;i<4;i++) Check(route[i-1]!=route[i], "two-stop visit must reverse");
        }
        float left = -1;
        Check(!StormEyeRules.Expired(false, 0f, ref left) && !StormEyeRules.Expired(false, 9.9f, ref left), "early rollback");
        Check(!StormEyeRules.Expired(true, 10f, ref left) && !StormEyeRules.Expired(false, 12f, ref left), "recross");
        Check(StormEyeRules.Expired(false, 22f, ref left), "late rollback");
        Check(Math.Abs(StormEyeRules.Undo(360, 100, 300) - 120) < 0.001, "lost separate modifier");
        Check(StormEyeRules.Undo(0,0,0)==0 && StormEyeRules.HealthFraction(0,300)==0, "resurrection");
        float max = 143;
        for (int i=0; i<500; i++) {
            float applied = max * 1.713f;
            float damaged = applied * 0.25f;
            max = StormEyeRules.Undo(applied, max, applied);
            Check(max == 143 && StormEyeRules.HealthFraction(damaged, applied) * max == 35.75f, "damage drift");
        }
        Check(StormEyeRules.Tier(0)==1 && StormEyeRules.Tier(3)==2 && StormEyeRules.Tier(50)==3,"growth cap");
        Console.WriteLine("PASS StormEye: route continuity, schedule, growth, re-entry, modifier and damage conservation");
    }
}
