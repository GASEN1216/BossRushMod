using System;
using System.Linq;
using BossRush;

internal static partial class Program
{
    private static void Check(bool ok, string why)
    {
        if (!ok) throw new Exception(why);
    }

    private static void Main()
    {
        TestCatalog();
        SplitByBridge();
        ReturnToOwnGate();
        ResumeWithCage();
        int[] givers = {5,2,0,4,8,7,3,6,1,2,9,0,5,6};
        int[] gifts = {500557,0,0,0,0,500574,500575,0,500558,500576,0,0,500577,0};
        Check(MyriadContracts.Rows.Length == 14 && MyriadContracts.Find(590399) == null && MyriadContracts.Find(590414)==null,"id bounds");
        Check(MyriadContracts.Residents.Distinct().Count() == 10, "ten residents");
        for (int i = 0; i < 14; i++)
        {
            var job = MyriadContracts.Find(590400+i);
            Check(job.Id == 590400+i && job.Resident == givers[i] && job.Item == gifts[i], "assignment " + i);
            Check(new[] { job.TitleZh,job.TitleEn,job.DescZh,job.DescEn,job.GoalZh,job.GoalEn,job.OfferZh,job.OfferEn,
                job.WaitZh,job.WaitEn,job.TurnZh,job.TurnEn,job.RewardZh,job.RewardEn }.All(s=>!string.IsNullOrWhiteSpace(s)),
                "missing copy " + i);
            Check((job.Money > 0) == (i == 0 || i == 8), "money " + i);
            Check(job.GrantsService == new[]{1,2,3,4,10}.Contains(i),"service " + i);
            Exercise(job.Id);
            Console.WriteLine($"PASS {job.Id} {job.TitleZh} {job.TitleEn} resident={job.Resident+1} gift={job.Item}");
        }
        Console.WriteLine("PASS 14 quests, prerequisites, one-time notification, cross-run invalidation");
    }

    private static void Exercise(int id)
    {
        bool accepts = false;
        int saved = 0;
        Func<int,bool> can = q=>accepts && q==id;
        Func<int,bool> mark = q=>{ Check(q == id && accepts && saved == 0,"unexpected completion"); saved++; return true; };
        var run = new MyriadQuestRun(can,mark);
        var g = new MyriadGrid();
        Action wrong, right;
        switch (id)
        {
            case 590400:
                wrong = () => { run.LightAtGate(28); for(int i=0;i<8;i++) run.WalkAcross(28,29,true,false); run.ReturnToLight(28,true);
                    run.LightAtGate(28); East(run); run.ReturnToLight(29,true); run.ReturnToLight(28,false); };
                right = () => { run.LightAtGate(28); East(run); run.ReturnToLight(28,true); };
                break;
            case 590401:
                wrong = () => { run.Joined(MyriadPair.ForgeCoal,false,g); var distant = g.Copy();
                    distant.Shift(new MyriadShift(false,0,2)); run.Joined(MyriadPair.ForgeCoal,true,distant); };
                right = () => run.Joined(MyriadPair.ForgeCoal,true,g);
                break;
            case 590402:
                wrong = () => { run.Joined(MyriadPair.StageInn,false,g,7);
                    foreach(int room in new[]{9,2,12}) run.Searched(g,room,7);
                    run.EndShow();
                    run.Joined(MyriadPair.StageInn,true,g,8);
                    foreach(int room in new[]{9,9,2,1,10,11}) run.Searched(g,room,8);
                    run.EndShow(); run.Searched(g,12,8); };
                right = () => { run.Joined(MyriadPair.StageInn,true,g,9); foreach(int room in new[]{9,2,12}) run.Searched(g,room,9); };
                break;
            case 590403:
                wrong = () => {
                    for(int i=0;i<50;i++) run.Entered(MyriadDeck.Gallery,i%27);
                    run.Entered(MyriadDeck.Well,0); run.Entered(MyriadDeck.Eaves,0);
                    run.Entered(MyriadDeck.Gallery,-1); run.Entered(MyriadDeck.Tower,16);
                    run.Entered((MyriadDeck)4,0);
                };
                right = () => {
                    for(int i=0;i<27;i++) run.Entered(MyriadDeck.Gallery,i);
                    run.Entered(MyriadDeck.Well,0); run.Entered(MyriadDeck.Eaves,0);
                    run.Entered(MyriadDeck.Tower,0);
                };
                break;
            case 590404:
                wrong = () => { run.TakeCage(); South(run); run.ReleaseBird(false,true);
                    run.TakeCage(); South(run); run.ReleaseBird(true,false); };
                right = () => { run.TakeCage(); South(run); run.ReleaseBird(true,true); };
                break;
            case 590405:
                wrong = () => { run.WatchmanPassed(1,0); run.WatchmanPassed(1,0); run.WatchmanPassed(2,1);
                    run.LeftWatchSpot(); run.WatchmanPassed(1,1); };
                right = () => { run.WatchmanPassed(1,1); run.WatchmanPassed(1,2); };
                break;
            case 590406:
                wrong = () => { run.DrawerClaimed(0,true); run.DrawerClaimed(0,true); run.DrawerClaimed(1,false); run.DrawerClaimed(100,true); };
                right = () => { foreach(int i in new[]{0,1,99}) run.DrawerClaimed(i,true); };
                break;
            case 590407:
                wrong = () => { run.WindowKill(1,true); run.WindowKill(2,true); run.ShotOutLamp(5);
                    run.WindowKill(4,false); run.WindowKill(5,true); run.WindowKill(5,true); };
                right = () => { run.ShotOutLamp(5); run.WindowKill(5,true); run.WindowKill(7,true); };
                break;
            case 590408:
                const MyriadDeck hall = MyriadDeck.Gallery;
                wrong = () => { run.GuardianFell(1,hall,2,hall,2); run.GuardianFell(0,hall,2,hall,8); run.GuardianFell(1,hall,2,hall,-1); };
                right = () => { run.GuardianFell(0,hall,2,hall,8); run.GuardianFell(1,hall,8,hall,-1); };
                break;
            case 590409:
                wrong = () => { run.Grabbed(); for(int i=0;i<3;i++) run.PuppetFell(i); };
                right = () => { for(int i=0;i<3;i++) run.PuppetFell(i); };
                break;
            case 590410:
                wrong = () => { run.JumpLanded(true,true,false); run.JumpLanded(false,true,true); run.JumpLanded(true,false,true); };
                right = () => run.JumpLanded(true,true,true);
                break;
            case 590411:
                wrong = () => { run.CornerJoined(7); run.CornerJoined(8); };
                right = () => run.CornerJoined(15);
                break;
            case 590412:
                wrong = () => { run.ReachedSun(0,true); run.ReachedSun(0,true); run.ReachedSun(1,false); run.ReachedSun(2,true); };
                right = () => { for(int i=0;i<3;i++) run.ReachedSun(i,true); };
                break;
            default:
                wrong = () => { run.HeardBeat(false,1); run.HeardBeat(true,47); };
                right = () => run.HeardBeat(true,46);
                break;
        }
        right();
        Check(saved == 0,"before acceptance " + id);
        accepts = true;
        wrong();
        Check(saved == 0,"counterexample " + id);
        run.Release();
        right();
        Check(saved == 0,"expired event " + id);
        run = new MyriadQuestRun(can,mark);
        right();
        right();
        Check(saved == 1,"not achievable " + id);
    }

    private static void SplitByBridge()
    {
        const MyriadDeck hall=MyriadDeck.Gallery, well=MyriadDeck.Well;
        int done=0;
        var run=new MyriadQuestRun(id=>id==590408,id=>{ ++done; return true; });
        run.GuardianFell(0,hall,34,well,-1); // 另一人还在空中
        run.GuardianFell(1,well,34,hall,34);
        run.GuardianFell(1,hall,31,well,34); // 同一成员的第二次回调
        run.GuardianFell(0,well,34,well,-1); // 与首个倒下的门神同屋
        Check(done==0,"Q09 credited before both fell in distinct rooms");
        run.GuardianFell(0,hall,34,well,-1);
        Check(done==1,"Q09 lost the same-numbered room after a bridge fall");
    }

    // 以下为实际过门顺序。东、西檐门在同一条通路的 28、29，31 → 24 是向东换边。
    private static void Walk(MyriadQuestRun run,bool eaves,bool cage,params int[] cells)
    {
        for(int i=1;i<cells.Length;i++) run.WalkAcross(cells[i-1],cells[i],eaves,cage);
    }

    private static void ReturnToOwnGate()
    {
        bool accepted=false;
        int done=0;
        MyriadQuestRun Visit() => new MyriadQuestRun(id=>accepted && id==590400,
            id=>{Check(accepted && id==590400,"Q01 invalid credit");++done;return true;});
        var run=Visit();
        run.LightAtGate(28);
        accepted=true;
        run.ReturnToLight(28,true);
        East(run);run.ReturnToLight(28,true);
        Check(done==0,"Q01 used a lamp lit before acceptance");

        run.Release();run=Visit();
        run.LightAtGate(29);
        Walk(run,true,false,29,28,29);
        run.ReturnToLight(29,true);
        Check(done==0,"Q01 credited an out-and-back instead of a circuit");
        Walk(run,true,false,29,30,31,24,25,26,27,28,29);
        run.ReturnToLight(29,true);
        Check(done==1,"Q01 failed to restart at the same lamp after walking west");

        run.Release();run=Visit();done=0;
        run.LightAtGate(28);
        Walk(run,true,false,28,29,30,29,28);
        run.ReturnToLight(28,false);
        East(run);run.ReturnToLight(28,true);
        Check(done==0,"Q01 restarted at an unlit gate or counted a reversal");
        // 刚才回到自己点亮的 28。再次出发不应要求重复消耗灯油。
        Walk(run,true,false,28,29,30,31);
        run.WalkAcross(-1,-1,false,false);
        Walk(run,true,false,31,24,25,26,27,28);
        run.ReturnToLight(28,true);
        Check(done==0,"Q01 joined two eastbound fragments across a floor change");
        East(run);
        Check(done==0,"Q01 credited a circuit before reaching the lamp");
        run.ReturnToLight(28,true);run.ReturnToLight(28,true);
        Check(done==1,"Q01 could not restart at its lit gate or credited twice");

        run.Release();run=Visit();done=0;
        run.ReturnToLight(28,true);East(run);run.ReturnToLight(28,true);
        Check(done==0,"Q01 retained a previous visit's lamp");
        run.LightAtGate(29);
        Walk(run,true,false,29,28);
        run.LightAtGate(28);
        Walk(run,true,false,28,29);
        run.ReturnToLight(29,true);
        Walk(run,true,false,29,30,31,24,25,26,27,28);
        run.ReturnToLight(28,true);
        Check(done==1,"Q01 passing the other lit gate stole the current circuit");

        run.Release();run=Visit();done=0;
        run.LightAtGate(28);Walk(run,true,false,28,29);
        run.LightAtGate(29);
        Walk(run,true,false,29,30,31,24,25,26,27,28);
        run.ReturnToLight(28,true);
        Check(done==1,"Q01 lighting the second gate erased the first circuit");
        Console.WriteLine("PASS Q01 accepted lamp, detour, return, two neighboring gates, fresh visit");
    }

    private static void ResumeWithCage()
    {
        bool accepted=false;
        int done=0;
        MyriadQuestRun Visit() => new MyriadQuestRun(id=>accepted && id==590404,
            id=>{Check(accepted && id==590404,"Q05 invalid credit");++done;return true;});
        var run=Visit();
        run.TakeCage();accepted=true;
        South(run);run.ReleaseBird(true,true);
        Check(done==0,"Q05 started without a pickup after acceptance");
        // 假定鸟房本趟位于格 0。两次南行加四次南行，隔着一次东行，不能拼成整圈。
        run.TakeCage();
        Walk(run,false,true,0,40,32,33,25,17,9,1,0);
        run.ReleaseBird(true,true);
        Check(done==0,"Q05 counted disjoint southern fragments");
        run.TakeCage();
        Walk(run,false,true,0,40,32);
        run.WalkAcross(32,24,false,false);
        Walk(run,false,true,24,16,8,0);
        run.ReleaseBird(true,true);
        Check(done==0,"Q05 credited a lap missing the cage for one crossing");
        run.TakeCage();
        Walk(run,false,true,0,40,32,33);
        Walk(run,false,true,33,25,17,9,1,41,33);
        Walk(run,false,true,33,32,40,0);
        Check(done==0,"Q05 missing the release back at the aviary");
        run.ReleaseBird(true,true);run.ReleaseBird(true,true);
        Check(done==1,"Q05 lost a fresh full lap after a detour or its return trip");

        run.Release();run=Visit();done=0;
        run.TakeCage();
        Walk(run,false,true,0,40,32);
        run.WalkAcross(-1,-1,false,true);
        Walk(run,false,true,32,24,16,8,0);
        run.WalkAcross(-1,-1,false,true);
        run.ReleaseBird(true,true);
        Check(done==0,"Q05 combined partial laps across floors");
        // 换层本身不算一步。笼仍在手里，可以在另一层连续走满，再回鸟房。
        run.TakeCage();
        run.WalkAcross(-1,-1,false,true);
        South(run);
        run.WalkAcross(-1,-1,false,true);
        Check(done==0,"Q05 completed before release");
        run.ReleaseBird(true,true);
        Check(done==1,"Q05 lost a carried cage or a completed lap on the way back");
        Console.WriteLine("PASS Q05 pickup, detour, full southern circuit, floor changes, release");
    }

    private static void East(MyriadQuestRun r)
    {
        Walk(r,true,false,28,29,30,31,24,25,26,27,28);
    }
    private static void South(MyriadQuestRun r)
    {
        Walk(r,false,true,0,40,32,24,16,8,0);
    }
}
