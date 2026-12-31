using System;
using System.Collections.Generic;
using BossRush;

internal static partial class Program
{
    // 在整图独立随机取样，把拼出的预警截面与真实命中函数对照，尤其看门洞和回绕点。
    private static void Effects()
    {
        var rng = new Random(2704);
        var axis = new MyriadPoint(1, 0);
        var origin = new MyriadPoint(4, -7);
        var all = new List<MyriadStrike>();
        foreach (float door in new[] { -97.3f, -48f, -14f, 0f, 47.5f, 81f })
            foreach (float gap in new[] { .2f, .75f, 1.4f, 6f }) all.Add(MyriadStrike.Push(origin, axis, door, gap));
        for (int i = 0; i < 4; i++)
            for (int j = 0; j < 4; j++)
                foreach (bool transpose in new[] { false, true })
                    all.Add(MyriadStrike.Both(origin, new MyriadCross(i, j, transpose)));
        for (int i = 0; i < 9; i++) all.Add(MyriadStrike.Pull(origin, i, i));
        all.Add(MyriadStrike.Palm(origin, 1.9f));
        all.Add(MyriadStrike.Aim(MyriadMove.LanternX, origin, axis, 0));
        foreach (MyriadMove move in Enum.GetValues(typeof(MyriadMove)))
            if (move != MyriadMove.Panel && move != MyriadMove.Push && move != MyriadMove.Cross && move != MyriadMove.Palm)
                all.Add(MyriadStrike.Aim(move, origin, new MyriadPoint(1, -2)));
        int points = 0;
        foreach (var strike in all)
        {
            bool field = strike.Move == MyriadMove.Cross || strike.Move == MyriadMove.Push;
            for (int k = -1; k < 2; k++)
            {
                float viewer = field ? k * 95f : 0;
                var mask = new MyriadFxMask(strike, strike.Origin + new MyriadPoint(viewer, viewer));
                for (int j = 0; j < 1000; j++)
                {
                    float x = (float)(rng.NextDouble() * (field ? 42 : 36) - (field ? 21 : 6)) + viewer;
                    float z = (float)(rng.NextDouble() * (field ? 42 : 12) - (field ? 21 : 6)) + viewer;
                    bool contains = false, edge = false;
                    foreach (var part in mask.Parts)
                    {
                        if (x < part.Start || x > part.End) continue;
                        float depth = mask.Width(part, x) - Math.Abs(z - part.Side);
                        edge |= Math.Abs(depth) < .0005f;
                        if (depth < 0) continue;
                        Check(!contains, "警示交叉处重复铺墨 " + strike.Move);
                        contains = true;
                    }
                    if (edge) continue;
                    bool hit = strike.Covers(strike.Origin + strike.Axis * x + strike.Axis.Left * z);
                    Check(contains == hit, "预警与判定不符 " + strike.Move + " x=" + x + " z=" + z);
                    ++points;
                }
            }
        }
        Console.WriteLine("FX masks agree with " + all.Count + " strikes over " + points + " positions");
    }
}
