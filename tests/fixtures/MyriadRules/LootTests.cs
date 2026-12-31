using System;
using System.Collections.Generic;
using System.Linq;
using BossRush;
using static Program;

internal static class LootTests
{
    static MyriadLootRules Build(int seed, bool courtyard, MyriadPattern beat, MyriadStates states)
    {
        var result = new MyriadLootRules(seed,courtyard,beat,states);
        var roofs=new SortedDictionary<int,string>();
        var hall=new SortedDictionary<int,string>();
        var well=new SortedDictionary<int,string>();
        var tower=new SortedDictionary<int,string>();
        for(int n=0;n<48;++n)
        {
            if (n%2==0 || n%12==1) roofs.Add(n,n==46 && courtyard ? "roof12" : "roof"+(n%12).ToString("00"));
            hall.Add(n,"hall"+(n==32?26:n==26?16:n).ToString("00"));
            well.Add(n,"well"+(n%14).ToString("00"));
            if(n<16) tower.Add(n,"tower0"+n%4);
        }
        result.Plan(MyriadDeck.Eaves,roofs);
        result.Plan(MyriadDeck.Gallery,hall);
        result.Plan(MyriadDeck.Well,well);
        result.Plan(MyriadDeck.Tower,tower);
        return result;
    }

    internal static void Run()
    {
        var fixedBoard = MyriadGrid.DealSafe(new Random(0),0,true);
        int first = fixedBoard.RoomAt(0);
        var route = new[] { first, fixedBoard.RoomAt(8), fixedBoard.RoomAt(16) };
        var initial=new Random(1227);
        MyriadGrid.DealSafe(initial,0,true);
        var state=MyriadStateTable.Roll(initial);
        var initialLoot=Build(1227, false, MyriadPattern.Plain,state);
        Check(state.Current(MyriadSite.Gear).Baseline && initialLoot.Prize==MyriadPrize.Sun,"初访齿轮转动时误指停轮大奖");
        var starter = initialLoot.Boxes;
        var lesson = starter.Single(b => b.Deck == MyriadDeck.Gallery && b.Room == first && b.Visible);
        Check(fixedBoard.LinkedRoom(route[0], MyriadGrid.North)==route[1] &&
              fixedBoard.LinkedRoom(route[1], MyriadGrid.North)==route[2],"教学路线不通");
        for (int roll=0; roll<100; ++roll)
        {
            Check(lesson.Quality(0,roll,first)>=5 && !lesson.Prize,"首访金灯拿不到好物");
            Check(starter.Where(b=>b!=lesson).All(b=>b.Quality(0,roll,first)==b.Quality(0,roll)) &&
                lesson.Quality(1,roll,first)==lesson.Quality(1,roll),"首访挤占其他奖池");
        }
        Console.WriteLine("First visit PASS north="+string.Join("-",route)+" loot rolls=100 other chests unchanged=239");
        // 与实机相同的随机数消耗顺序。只开实际可到的暗格。覆盖种子 2 与 5 的旧问题。
        int audited=0;
        for(int seed=0;seed<10000;++seed)
        {
            var stream=new Random(seed);
            MyriadGrid.DealSafe(stream,0,false);
            var deal=MyriadStateTable.Roll(stream);
            bool turning=deal.Current(MyriadSite.Gear).Baseline;
            foreach(bool unlocked in new[]{false,true})
            {
                var check=Build(seed,unlocked,(MyriadPattern)(seed%4),deal);
                if(!turning)Check(check.Reveal(MyriadLatch.Gear,0),"停转未开箱");
                if(unlocked)check.Reveal(MyriadLatch.Courtyard,0);
                check.Reveal(MyriadLatch.Sun,31);
                var box=check.Boxes.Single(x=>x.Prize);
                Check(box.Visible && box.Latch.ToString()==check.Prize.ToString(),"提示未指向可得大奖");
                Check(!check.Reveal(MyriadLatch.Gear,0),"转动或重复停轮给奖");
                audited++;
            }
            if(seed>100)continue;
            var before=Build(seed,false,MyriadPattern.Plain,deal.With(MyriadSite.Pharmacy,"shut"));
            var after=Build(seed,false,MyriadPattern.Plain,deal.With(MyriadSite.Pharmacy,"ransacked"));
            var totals=new int[2];
            for(int j=0;j<2;j++)
            {
                var plan=j==0?before:after;
                foreach(var box in plan.Boxes)
                {
                    var n=plan.Stock(box,new Random(box.Seed));
                    Check(n>0,"翻药后空柜");
                    if(box.Kit=="hall06" && box.Visible)totals[j]+=n;
                    else Check(n==box.Count(new Random(box.Seed)),"误减其他库存");
                }
            }
            Check(totals[0]-totals[1]==2,"翻柜没有恰少两样药");
        }
        Console.WriteLine("Prize reachability PASS first=1227 random="+audited+" Pharmacy paired=101");
        var draws = new int[3];
        var low = new int[3];
        int red5 = 0, red6 = 0;
        for(int n=0;n<10000;++n)
        {
            bool court = (n&1)==1;
            var plan = Build(7919*n,court,(MyriadPattern)(n%4),default(MyriadStates).With(MyriadSite.Gear,"stopped"));
            (court ? draws : low)[(int)plan.Prize]++;
            var boxes=plan.Boxes;
            Check(boxes.Count==240 && boxes.Count(x=>x.Deck==MyriadDeck.Gallery && x.RingId==1)==100 &&
                  boxes.Count(x=>x.Deck==MyriadDeck.Gallery && x.RingId==2)==30, "三圈数量");
            Check(boxes.Count(x=>x.Tokens>0)==4 && boxes.Sum(x=>x.Tokens)==(n%4==1?6:4),"急鼓额外两令");
            var store=boxes.Single(x=>x.Latch==MyriadLatch.Store);
            Check(store.Room==32 && store.Corner==2 && !store.Visible && !store.TryOpen(),"百斗里间提前出现");
            Check(plan.Reveal(MyriadLatch.Store,0) && !plan.Reveal(MyriadLatch.Store,0) &&
                  !store.Prize && store.TryOpen() && !store.TryOpen(),"钥匙与楼主重复开里间");
            Check(plan.Reveal(MyriadLatch.Sun,15) && !boxes.Any(x=>x.Prize),"普通晒屋冒领");
            Check(plan.Reveal(MyriadLatch.Sun,34) && !plan.Reveal(MyriadLatch.Sun,34),"晒屋重复");
            Check(plan.Reveal(MyriadLatch.Gear,0) && !plan.Reveal(MyriadLatch.Gear,0),"大齿轮一次");
            Check(plan.Reveal(MyriadLatch.Courtyard,0)==court && !plan.Reveal(MyriadLatch.Courtyard,0),"四角院解锁");
            for(int i=30;i<34;++i) plan.Reveal(MyriadLatch.Sun,i);
            var prize=boxes.Single(x=>x.Prize);
            Check(prize.Room==34 || prize.Latch!=MyriadLatch.Sun,"晒屋应取首间被晒的头目屋");
            Check(prize.TryOpen() && !prize.TryOpen(),"重复开箱");
            for(int k=0;k<100;k++)
            {
                int grade=prize.Quality(0,k);
                if (grade==5) ++red5; else if(grade==6) ++red6; else throw new Exception("大奖档次");
            }
            if(n>30)continue;
            Check(boxes.GroupBy(b=>(int)b.Deck*1000+b.Room*4+b.Corner).All(g=>g.Count()==1),"两个箱子占同一位置");
            foreach(var b in boxes)
            {
                if(b.Deck==MyriadDeck.Gallery && b.Room>=40 && b.Room<44)
                    Check(b.Corner!=new[]{1,2,3,0}[b.Room-40],"缺角悬空");
                if(b.Latch==MyriadLatch.Back || b.Latch==MyriadLatch.Front)
                {
                    b.Flip(false);
                    Check(b.TryOpen()==(b.Latch==MyriadLatch.Front),"正面错");
                    b.Flip(true);
                    Check(b.TryOpen()==(b.Latch==MyriadLatch.Back),"背面错");
                    b.Flip(false);
                    Check(!b.TryOpen(),"翻回刷箱");
                }
                int[] counts=new int[9];
                for(int j=0;j<100;j++)counts[b.Quality(1,j)]++;
                int[] expected=b.RingId==0?new[]{35,35,22,8}:b.RingId==1?new[]{30,37,25,8}:new[]{25,45,24,6};
                Check(counts.Skip(b.RingId+1).Take(4).SequenceEqual(expected),"品质表");
            }
        }
        Check(low[2]==0 && low.Take(2).All(i=>Math.Abs(i-2500)<100) && draws.All(i=>Math.Abs(i-1667)<100),"未解锁不应抽四角院");
        Check(MyriadLootRules.Allowed(100000) && !MyriadLootRules.Allowed(100001) && !MyriadLootRules.Allowed(-1),"单价");
        Check(red5==800000 && red6==200000,"大奖首格概率");
        Console.WriteLine("MyriadLoot PASS layouts=10000 boxes=240 x 10000 prize draws locked={0} unlocked={1} Q5/Q6={2}/{3} (mean=5.20)",
            string.Join(",",low),string.Join(",",draws),red5,red6);
    }
}
