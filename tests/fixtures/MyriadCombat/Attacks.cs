using System;
using System.Collections.Generic;
using System.Linq;
using BossRush;
using P = BossRush.MyriadPoint;
using M = BossRush.MyriadMove;

internal static partial class Program
{
    private static readonly P East = new P(1, 0), North = new P(0, 1);
    private static readonly int[] Frames = { 12, 30, 60, 120 };
    private static readonly HashSet<M> Tested = new HashSet<M>();
    private enum Choice { Idle, HalfStep, Advance, Evade, Roll, Wall, Interrupted }

    private static void Attacks()
    {
        Check(MyriadSeamShot.TryTrace(new P(-12,-9), new P(12,9), new P(6,0), East, out var shot), "seam");
        Case(MyriadChief.Drum, MyriadStrike.Push(default, East, 4, 2), default, East * 4);
        Case(MyriadChief.Drum, MyriadStrike.Push(default, East, 0, 0), North * 9, North * 13);
        Lane(MyriadChief.Drum, M.Visitors);
        Lane(MyriadChief.Drum, M.Cannon);
        Case(MyriadChief.Drum, MyriadStrike.Pull(default, 4, 0), default, North * 2);
        Case(MyriadChief.Drum, MyriadStrike.Aim(M.FirstMallet, default, East), East * 2.5f, East * 4.5f);
        Case(MyriadChief.Drum, MyriadStrike.Aim(M.LateMallet, default, East), East * 2.5f, East * -1);
        Case(MyriadChief.Drum, MyriadStrike.Both(default, new MyriadCross(1,0,false)), new P(24,10), new P(24,14));
        Case(MyriadChief.Mirror, shot.Returning(true), shot.Muzzle, shot.Muzzle + North * 2);
        Case(MyriadChief.Shadow, MyriadStrike.Palm(default, 0), default, North * 4);
        foreach (M content in new[]{M.Fire, M.Poison, M.Needles, M.Smoke})
        {
            bool line = content == M.Needles;
            var drawer = new MyriadDrawer(59, content, line ? East * -10 : default, East, 0);
            Case(MyriadChief.Drawers, drawer.Tell, default, North * (line ? 2 : 3.25f));
        }
        Lane(MyriadChief.Beam, M.BeamShot);
        Lane(MyriadChief.Gates, M.GateShot);
        Lane(MyriadChief.NightWatch, M.Charge);
        Lane(MyriadChief.Lanterns, M.LanternX);
        Case(MyriadChief.Lanterns, MyriadStrike.Aim(M.LanternZ,North * -10,North), default, East * 2);
        Lane(MyriadChief.Abacus, M.AbacusShot);
        Case(MyriadChief.BackGunner, shot.Returning(false), default, North * 2);
        Lane(MyriadChief.InkLine, M.Cut);
        Lane(MyriadChief.Strings, M.StringsShot);
        Case(MyriadChief.Strings, MyriadStrike.Aim(M.Grab,default, East), default, East * 1.5f);
        Check(Tested.Count == Enum.GetValues(typeof(M)).Length, "untested attack");
        Tower();
        Masters();
        MinorChiefs();
        InkTiming();
        InkShots();
        EdgeShots();
        Console.WriteLine("COMBAT PASS " + Tested.Count + " moves, 12/30/60/120 Hz, 0.35/0.45 s, body 0.45 m");
    }

    private static void Lane(MyriadChief chief, M move)
    {
        Case(chief, MyriadStrike.Aim(move, East * -10, East), default, North * 2);
    }

    // 沿用 StormLordTests 的持枪起跑加速度、步速。实数米，反应后从零起跑，不向下一格取整。
    private static float Walk(float t)
    {
        if (t <= 0) return 0;
        const float speed = 4.6f, accel = 70f;
        return t < speed / accel ? .5f * accel * t * t : speed * (t - .5f * speed / accel);
    }

    private static void Case(MyriadChief chief, MyriadStrike strike, P target, P safe)
    {
        float route = (safe - target).Length;
        string id = chief + "/" + strike.Move;
        Tested.Add(strike.Move);
        Check(strike.Covers(target) && !strike.Covers(safe), "paint " + id);
        Check(!strike.CanArm(target, safe, route, true), "blocked start " + id);
        Check(!strike.CanArm(target, target, 0, false), "no safe cell " + id);
        Check(!strike.CanArm(target, safe, 99, false), "no way out " + id);
        Check(!strike.CanArm(target, safe, .1f, false), "fake short path " + id);
        foreach (int hz in Frames)
        foreach (float reaction in new[] { .35f, .45f })
        foreach (Choice choice in Enum.GetValues(typeof(Choice)))
        {
            var gate = new MyriadImpactGate();
            var tell = new MyriadTell(strike, 0, target, safe, route, false);
            Check(tell.Pending, "cannot start " + id);
            float start = (float)Math.Ceiling(reaction * hz) / hz;
            var escape = (safe - target).Normal;
            int hits = 0;
            for (int i = 0; i <= (int)Math.Ceiling(strike.Delay * hz) + 3; i++)
            {
                float time = (float)i / hz;
                P feet = target;
                // Advance 的锁定点是直跑者按现有方向和速度到点的位置。测试他不中途转向。
                if (choice == Choice.Advance)
                {
                    bool mallet = strike.Move == M.FirstMallet || strike.Move == M.LateMallet;
                    feet += (mallet ? strike.Axis.Left : strike.Axis) * ((time - strike.Delay) * 4.6f);
                }
                if (choice == Choice.HalfStep) feet += escape * Math.Min(.5f, Walk(time - start));
                if (choice == Choice.Evade) feet += escape * Math.Min(route, Walk(time - start));
                if (choice == Choice.Interrupted && time >= start) tell.Cancel();
                bool rolling = choice == Choice.Roll && time >= strike.Delay - .1f && time < strike.Delay + .1f;
                bool wall = choice == Choice.Wall && time >= start;
                if (!tell.Resolve(time, feet, wall, rolling, ref gate)) continue;
                Check(time >= strike.Delay && time < strike.Delay + 1.01f / hz, "timing " + id);
                hits++;
            }
            bool hit = choice == Choice.Idle || choice == Choice.Advance || choice == Choice.HalfStep;
            Check(!tell.Pending && hits == (hit ? 1 : 0), $"{id} {choice} hz={hz} delay={reaction} got {hits}");
        }
        Console.WriteLine($"CASE {id} delay={strike.Delay:F2} safe={route:F2}m impact={strike.HeavyDamage:F2} still + straight + half + evade - roll - wall - cancel -");
    }

    private static void Tower()
    {
        var drum = new MyriadDrummerRules();
        Check(drum.UpdateLife(1351,1800,0) == 0 && !drum.PickUp(0), "premature mallet");
        Check(drum.UpdateLife(1350,1800,1) == 1 && drum.UpdateLife(1500,1800,2) == 0 &&
            drum.UpdateLife(1000,1800,3) == 0 && !drum.Double, "quarter duplication");
        Check(drum.UpdateLife(900,1800,7) == 1 && drum.Double, "half phase");
        Check(drum.PickUp(11) && !drum.PickUp(11), "old drop extended");
        Check(!drum.StrikeBack(true,4,1,out _) && drum.StrikeBack(true,3,-1,out var selected) &&
            selected.Destination(12) == 15 && selected.Destination(0) == 0 && !drum.StrikeBack(true,3,-1,out _), "steal and strike");
        Check(drum.UpdateLife(450,1800,12) == 1 && !drum.PickUp(22), "10 s exclusive");
        var burst = new MyriadDrummerRules();
        Check(burst.UpdateLife(300,1800,1) == 3 && burst.PickUp(10.99f) && burst.PickUp(10.99f)
            && burst.PickUp(10.99f) && !burst.PickUp(10.99f), "multiple thresholds");
        Check(burst.StrikeBack(false,1,1,out var shift) && shift.Destination(13) == 1, "vertical wrap");
        var closed = MyriadStrike.Push(default, East, 4, 0);
        var doorway = MyriadStrike.Push(default, East, 4, 2);
        Check(closed.Covers(East * 4) && !doorway.Covers(East * 100) && doorway.Covers(East * 6)
            && !doorway.Covers(North * 14), "door clearance/row");
        var red = new MyriadGuest(true, 13);
        var dark = new MyriadGuest(false, 0);
        Check(red.Red && red.DrummerMask == 5 && !dark.Red && dark.Armed, "door lights");
        dark.ShiftAway();
        Check(!dark.Armed, "cannon on moved room");
        // 墙截短的针雨：墙这边照旧打得到，墙那边不打。截不长，也不会截没。
        foreach (var way in new[]{East, North, new P(1,-2).Normal})
        foreach (float wall in new[]{0f, .3f, 1.4f, 3.85f, 7.2f, 40f})
        {
            var needles = MyriadStrike.Aim(M.Needles, default, way);
            var cut = needles.Until(wall);
            float left = Math.Max(.5f, Math.Min(needles.Reach, wall));
            Check(Math.Abs(cut.Reach-left) < .0001f && cut.HalfWidth == needles.HalfWidth && cut.Delay == needles.Delay &&
                cut.Move == needles.Move, "cut strike shape");
            for (float d=.05f; d<needles.Reach; d+=.1f)
                Check(Math.Abs(d-left)<.01f || cut.Covers(way*d) == (d < left), "strike beyond wall");
        }
        var a = MyriadStrike.Aim(M.FirstMallet,default,East);
        var b = MyriadStrike.Aim(M.LateMallet,default,East);
        Check(a.Delay == 1 && b.Delay == 1.75f && b.Covers(East) && !b.Covers(East * -1), "double half beat");
        var gate = new MyriadImpactGate();
        Check(gate.Accept(1) && !gate.Accept(1) && !gate.Accept(1.2f) && gate.Accept(1.75f), "impact spacing");
        for (int line=0; line<4; line++)
        for (int other=0; other<4; other++)
        foreach (bool transpose in new[]{true,false})
        {
            var cross = MyriadStrike.Both(default,new MyriadCross(line,other,transpose));
            int safe = 0;
            for (int i=0; i<16; i++)
            {
                var at = new P(i % 4 * 24, i / 4 * 24);
                if (!cross.Covers(at)) safe++;
                Check(cross.Covers(at) == cross.Covers(at + new P(-96,96)), "tower seams");
            }
            Check(safe == 3 && cross.Delay == 2f, "safe cells");
        }
        var locked = MyriadStrike.Both(default,new MyriadCross(1,0,false));
        Check(!locked.CanArm(default,new P(24,24),34,false), "unreachable safe cell");
        foreach (int hz in Frames)
        {
            var panels = new MyriadDrummerRules();
            panels.BeginPanels(0);
            var order = new[] {4,1,0,2,5,8,7,6,3};
            int withdrawn = 0;
            for (int frame = 0; frame <= hz * 6; frame++)
            {
                float time = (float)frame / hz;
                for (int i = 0; i < order.Length; i++)
                {
                    if (!panels.Withdraw(order[i], i, time)) continue;
                    Check(time >= 1.5f + .5f * i && time < 1.5f + .5f * i + 1.01f/hz, "panel timing");
                    withdrawn++;
                }
                int at = MyriadStrike.PanelAt(East * Walk(time - .5f));
                Check(at < 0 || (panels.Removed & (1 << at)) == 0, "no escape from panels");
            }
            Check(panels.Removed == 511 && withdrawn == 9 && !panels.Land(false,6), "forced fall counter");
            Check(panels.Land(true,6) && panels.StunnedUntil == 10 && !panels.Land(true,7), "voluntary fall counter");
            panels.EndPanels();
        }
        Console.WriteLine("TOWER PASS 32 patterns, 9 panels, two beats, 3 thresholds, red pair, dark cannon, 4 s stun, 10 s expiry");
    }

    private static void Masters()
    {
        for (int first = 0; first < 9; first++)
        {
            var shot = new MyriadMirrorHit();
            Check(shot.Hit(first) && !shot.TryReturn(false), "mirror shot duplicated");
            for (int i = 0; i < 9; i++) Check(!shot.Hit(i), "duplicate image " + i);
        }
        var wall = new MyriadMirrorHit();
        var miss = new MyriadMirrorHit();
        Check(!wall.TryReturn(true) && !wall.TryReturn(false) && miss.TryReturn(false) &&
              !miss.TryReturn(false) && miss.Hit(0), "mirror miss/wall");
        var lights = new MyriadScreens();
        for (int i = 0; i < 4; i++)
        {
            Check(lights.Lit(i), "dark before break");
            lights.Extinguish(i, i);
            Check(!lights.Lit(i), "still lit");
        }
        Check(MyriadStrike.Palm(default,.1f).Covers(East * 3) && !MyriadStrike.Palm(default,5).Covers(East * 3), "shadow size");
        lights.Relight(14.999f);
        Check(!lights.Lit(0), "premature relight");
        lights.Relight(15);
        Check(lights.Lit(0) && !lights.Lit(1), "relight one");
        lights.Relight(60);
        for (int i = 0; i < 4; i++) Check(lights.Lit(i), "missing relight");
        for (int i = 0; i < 100; i++)
        foreach (M kind in new[] { M.Fire, M.Poison, M.Needles, M.Smoke })
        {
            var win = new MyriadDrawer(i,kind,default,East,0);
            var late = win;
            Check(!win.Open((i+1)%100,true,1) && !win.Open(i,false,1) && win.Open(i,true,1.499f)
                && !win.Open(i,false,1.5f) && !win.Open(i,true,1.499f), "drawer stolen twice");
            Check(!late.Open(i,true,1.5f) && late.Open(i,false,1.5f) && late.Tell.Move == kind, "late drawer");
            Check((late.Tell.HeavyDamage == 0) == (kind == M.Smoke), "smoke damage");
        }
        var beam = new MyriadBeam();
        Check(!beam.Grounded(0) && beam.CutRope(2) && !beam.CutRope(7) && beam.Grounded(9.99f)
            && !beam.Grounded(10), "rope window");
        Check(MyriadGatePair.Damage(100,5,5,true) == 25 && MyriadGatePair.Damage(100,5,4,true) == 100 &&
              MyriadGatePair.Damage(100,5,5,false) == 100, "gate pair defense");
        Console.WriteLine("MASTERS PASS 9 receivers, 4 screens, 100 x 4 drawers, 8 s rope, 75% defense");
    }

    private static void FollowLantern(bool row, int hz)
    {
        var axis = row ? East : North;
        int loop = row ? 192 : 144;
        // 两趟灯程，起步距灯 3 米。独立模拟地面轨迹和灯在视野外换边，检查发奖那一帧的实走距离。
        foreach (string run in new[]{"ordinary", "detour", "tired", "lapped", "still", "reverse", "backAndForth", "skip", "hit", "leave"})
        {
            var trail = new MyriadLanternTrail();
            int awards = 0;
            // 真实 20 Hz 步跑交替约 35.8 秒净进 180 米。灯已从背后进了同屋，尚未追上人。
            float speed = run == "tired" ? 5.02f : run == "lapped" ? 12f : run == "detour" ? 6f : run == "backAndForth" ? 12f : 6.9f;
            for (int i=0;i<=40*hz;++i)
            {
                float t = (float)i/hz;
                float lamp = 3 + t * loop / 20f;
                while (lamp > loop*.5f) lamp -= loop;
                float distance = speed * t;
                if (run == "reverse") distance *= -1;
                // 站住让灯经过再冲刺，不能把两圈的净进度相加。
                if (run == "lapped") distance = t < 8 ? 1.5f*t : 12f + Math.Max(0,t-22)*12;
                if (run == "still") distance = 0;
                if (run == "backAndForth") distance = 12 * (1 - Math.Abs(1 - t%2));
                // 第 20 秒刚好还差最后几米，重来时只剩 20 秒，两种方向均不够跑完一圈。
                if (run == "skip" && t >= 20) distance += loop;
                float z = run == "leave" && t >= 20 && t <= 21 ? 24 : 0;
                var point = axis * distance + axis.Left * z;
                if (!trail.Step(row,point,axis*lamp,1f/hz,speed,run=="hit" && t>=16)) continue;
                Check(distance >= loop-.001f && distance < loop+speed/hz+.002f, "early or late trail " + run);
                awards++;
            }
            Check(awards == (run=="ordinary" || run=="detour" || run=="tired" ? 1 : 0), "lantern follow " + run);
        }
    }

    private static void InkTiming()
    {
        var watch = new MyriadNightWatch();
        Check(!watch.Knock(true), "first knock");
        // 预告找不到落脚点时会多次试探，不能多敲或吃掉这一拍。
        Check(watch.NextCharge('二') && watch.NextCharge('二') && !watch.NextCharge('三'), "preview mutated count");
        Check(watch.Knock(true,'二') && !watch.Knock(true,'一'), "editing does not interrupt a lap");
        watch.Travel(191);
        Check(!watch.NextCharge('一'), "one more metre before charging again");
        watch.Travel(1);
        Check(watch.Knock(true,'一'), "one knock after completing a lap");
        foreach (int hz in Frames)
        {
            var wood = new MyriadWoodSteps();
            float dt = 1f / hz;
            for (int i=0;i<12*hz;i++) Check(wood.Wait('未',true,0,dt), "watched puppet moved");
            int fast = 0;
            for (int i=0;i<3*hz;i++)
            {
                Check(!wood.Wait('未',false,0,dt), "unwatched puppet stayed frozen");
                if (wood.Hurry) fast++;
            }
            Check(Math.Abs(fast*dt-1.5f) <= dt+.001f, "banked steps depend on frame rate or exceed cap");
            wood = default;
            for (int i=0;i<3*hz/2;i++) Check(wood.Wait('未',false,0,dt), "unwatched puppet did not bank steps");
            for (int i=0;i<3*hz/2;i++)
                Check(!wood.Wait('未',false,0,dt) && wood.Hurry, "full steps not spent on the chase");
            for (int i=0;i<3*hz;i++)
                Check(!wood.Wait('未',false,0,dt) && !wood.Hurry, "same mark banked a second time");
            wood = default;
            for (int i=0;i<hz/2;i++) wood.Wait('未',false,0,dt);
            for (int i=0;i<hz;i++) Check(wood.Wait('木',true,0,dt), "erased mark overrode eye contact");
            for (int i=0;i<hz/2;i++)
                Check(!wood.Wait('木',false,0,dt) && wood.Hurry, "lost steps on erasure");
            Check(!wood.Wait('木',false,0,dt) && !wood.Hurry, "partial bank gave a full sprint");
            wood.Wait('未',false,0,dt);
            wood.Wait('木',true,0,dt);
            Check(!wood.Wait('未',false,0,dt) && wood.Hurry, "repeated edits froze the chase");
            wood = default;
            wood.Wait('未',true,0,dt);
            Check(wood.Wait('末',false,2,dt) && !wood.Hurry, "late puppet spent steps from old mark");
            Check(!wood.Wait('末',false,0,dt), "last puppet waiting for dead companions");
            Check(wood.Wait('末',true,0,dt) && !wood.Wait('木',false,2,dt), "ordinary mark keeps a delay");
        }
    }

    private static void InkShots()
    {
        // 斜穿、擦过、反向、射程不够和站在原地。前后端点都在闸外也要拦到快弹。
        bool Meets(P toward, P step) => (toward - step * MyriadShutter.Nearest(toward,step)).Length <= 2.5f;
        Check(Meets(new P(8,6),new P(32,24)), "fast diagonal shot skipped the gate");
        Check(Meets(new P(8,2.5f),East*20) && !Meets(new P(8,2.51f),East*20), "edge of gate");
        Check(!Meets(East*5f,East*-12f) && !Meets(East*5f,East*2f), "extended shot beyond its path");
        Check(Meets(East,default) && !Meets(East*3f,default), "stationary lantern");
        foreach (int hz in Frames)
        {
            var gate = new MyriadShutter();
            int held = 0;
            for (int tick=0;tick<hz*5;tick++)
                if (gate.Hold(7+tick/(float)hz,true,true)) held++;
            Check(Math.Abs(held/(float)hz-1.25f) <= 1f/hz, "gate renewed while the same shot was inside");
            var next = new MyriadShutter();
            Check(!next.Hold(10,true,false) && !next.Hold(11,false,true), "consumed catch without crossing");
            Check(next.Hold(12,true,true) && next.Hold(12+1f/hz,true,false), "shot released too soon");
            Check(!next.Hold(12.5f,false,true) && !next.Hold(12.6f,true,true), "lifting and closing caught a shot twice");
        }
    }

    private static void MinorChiefs()
    {
        foreach (bool row in new[] { true,false })
        {
            var watch = new MyriadNightWatch();
            float before = watch.SpeedFactor;
            for (int i=1; i<=3; i++)
            {
                Check(watch.Knock(row) == (i == 3) && watch.SpeedFactor > before, "third knock");
                before = watch.SpeedFactor;
            }
            watch.Travel(row ? 191 : 143);
            Check(watch.Running && !watch.Knock(row), "watchman shortcut");
            watch.Travel(1);
            Check(!watch.Running && !watch.Knock(row), "watchman restart");
            var axis = row ? East : North;
            var sweep = MyriadRollingLights.Sweep(row,default,-1,1,default);
            foreach (var at in new[]{sweep.Origin,sweep.Origin + axis * sweep.Reach})
            {
                float sign = at.Dot(axis) < 0f ? -1f : 1f;
                Check(sweep.Covers(at + axis * sign * 1.44f) && !sweep.Covers(at + axis * sign * 1.46f), "sweep endpoint");
                Check(!sweep.Covers(at + axis * sign + axis.Left * 1.1f), "rounded end");
            }
            var atRest = MyriadRollingLights.Sweep(row,default,0,0,default);
            Check(atRest.Covers(East * 1.44f) && !atRest.Covers(East * 1.46f), "stationary lantern");
            foreach (int hz in Frames)
            {
                FollowLantern(row,hz);
                int crossings = 0;
                bool inside = false;
                for (int n = -hz; n < 41 * hz; n++)
                {
                    float t0 = (float)n / hz, t1 = (float)(n + 1) / hz;
                    bool at = MyriadRollingLights.Swept(row,default,t0,t1,default);
                    if (at && !inside) crossings++;
                    inside = at;
                    Check(!MyriadRollingLights.Swept(row,default,t0,t1,new P(24,24)), "safe intersection");
                }
                Check(crossings == 3, "periodic crossings");
                Check(!MyriadRollingLights.Swept(row,default,9.9f,10.1f,default), "teleport damage");
                Check(MyriadRollingLights.Swept(row,default,9.9f,10.1f,row ? East * 96 : North * 72), "boundary gap");
                Check(MyriadRollingLights.Swept(row,default,-1,1,default), "tunnel");
            }
        }
        Console.WriteLine("LANTERN PASS 2 axes, 4 rates, 6.0 and 6.9 m/s, no credit for standing, reversal, oscillation, teleport, hit or leaving");
        var calls = new MyriadCalls();
        Check(calls.MaySpeak(0,"CALL.Guard"), "first contact");
        calls.Spoke(0,"CALL.Guard");
        Check(!calls.MaySpeak(0,"CALL.roll") && !calls.MaySpeak(1,"B06.call"), "concurrent call");
        Check(calls.MaySpeak(4,"B06.call") && !calls.MaySpeak(4,"CALL.roll"), "boss priority");
        calls.Spoke(4,"B06.call");
        Check(!calls.MaySpeak(5,"B06.echo") && calls.MaySpeak(8,"B06.echo"), "paired reply");
        calls.Hold(13);
        Check(!calls.MaySpeak(14,"CALL.roll") && calls.MaySpeak(17,"CALL.roll"), "drumkeeper interrupts");
        Check(!calls.MaySpeak(240,"CALL.Guard") && new MyriadCalls().MaySpeak(0,"CALL.Guard"), "once per raid");
        var counter = new MyriadAbacus();
        int serial = 0;
        for (int cycle = 0; cycle < 28; cycle++)
        {
            counter.Reload();
            Check(!counter.CountingAloud, "silent after reload");
            for (int i=1; i<=cycle; i++)
            {
                serial++;
                for (int pellet=0; pellet<8; pellet++)
                    Check(counter.OnShot(serial) == (i%7 == 0), "seventh shot");
                Check(counter.CountingAloud == (i%7 == 5 || i%7 == 6), "spoken count must match shell, not pellets");
            }
        }
        Console.WriteLine("CALL PASS priority, overlap, once per raid, 28 magazines with eight pellets per shot");
        var line = MyriadStrike.Aim(M.Cut,default,East);
        Check(line.Delay == 1.5f && line.Side(East) == 0 && line.Side(North) == 1 && line.Side(North * -1) == -1, "sliding sides");
        for (int mask=0; mask<8; mask++)
        {
            Check(MyriadStrings.Shoots(mask) == (mask != 0), "strings shot");
            for (int i=0; i<3; i++)
                Check(MyriadStrings.Advances(i,mask) != ((mask & (1 << i)) != 0), "puppet gaze");
        }
        Check(!MyriadStrings.Advances(3,0) && MyriadStrings.Bind == 2, "puppet cap");
        Console.WriteLine("MINORS PASS both laps, crossing and seam, 28 reloads / 8 pellets, 1.5 s line, 8 gaze masks / 2 s bind");
    }

    private static void EdgeShots()
    {
        var min = new P(-17,-8);
        var max = new P(23,13);
        var at = new P(5,1);
        Check(!MyriadSeamShot.TryTrace(min,max,at,default,out _) &&
            !MyriadSeamShot.TryTrace(min,max,new P(26,5),East,out _), "invalid edge shot");
        int trials = 0;
        for (int x=-12; x<=12; x++)
        for (int z=-12; z<=12; z++)
        {
            if (x == 0 && z == 0) continue;
            var direction = new P(x,z).Normal;
            var victim = at - direction * 4;
            Check(MyriadSeamShot.TryTrace(min,max,at,at - victim,out var trace), "edge shot missing");
            var line = trace.Returning(false);
            foreach (var v in new[]{trace.Exit,trace.Return})
            {
                Check(v.X >= min.X-.0001f && v.X <= max.X+.0001f && v.Z >= min.Z-.0001f && v.Z <= max.Z+.0001f,
                    "flash outside screen");
                Check(Math.Abs(v.X - min.X)<.0001f || Math.Abs(v.X - max.X)<.0001f ||
                    Math.Abs(v.Z - min.Z)<.0001f || Math.Abs(v.Z - max.Z)<.0001f, "flash inside screen");
                Check(Math.Abs((v - at).Dot(direction.Left)) < .0001f, "flash alignment");
            }
            Check((trace.Exit-at).Dot(direction)>0 && (trace.Return-victim).Dot(direction)<0 &&
                (line.Origin-trace.Return).Length<.0001f && line.Axis.Dot(direction)>.9999f &&
                (line.Origin + line.Axis * line.Reach - trace.Exit).Length<.0001f &&
                line.Covers(victim) && !line.Covers(victim + direction.Left * 1.5f), "shot alignment");
            trials++;
        }
        Console.WriteLine("RAYS PASS " + trials + " directions on off-center rectangle, both edge flashes checked against returning segment");
    }
}
