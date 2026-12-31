using System;
using BossRush;
using static Program;
using R = BossRush.MyriadGearRules;

internal static class GearTests
{
    internal static void Run()
    {
        float x,y;
        Check(!R.Opposite(.2f,.5f,.8f,.1f,out x,out y), "画面内过早回程");
        Check(!R.Opposite(-.2f,.5f,-.4f,.1f,out x,out y), "画外子弹重复回程");
        Check(R.Opposite(.25f,.75f,1.25f,.25f,out x,out y) && x==0 && Math.Abs(y-.375f)<.00001f, "偏斜弹道");
        Check(R.Opposite(.25f,.75f,-.5f,1.5f,out x,out y) && x==1 && y==0, "西北角一次跨两边");
        Check(R.Opposite(.1f,.3f,.1f,-3f,out x,out y) && x==.1f && y==1, "高速直穿");
        Check(R.Opposite(.5f,.5f,2f,1.25f,out x,out y) && x==0 && y==.75f, "先擦横边");
        int n=0;
        var random=new Random(20261227);
        for (int i=0;i<10000;i++)
        {
            float x0=(float)random.NextDouble(), y0=(float)random.NextDouble();
            float x1=(float)(random.NextDouble()*3-1), y1=(float)(random.NextDouble()*3-1);
            bool crossed=R.Opposite(x0,y0,x1,y1,out x,out y);
            if (!crossed) { Check(x1>=0 && x1<=1 && y1>=0 && y1<=1, "漏掉出界"); continue; }
            n++;
            double px=x==0 ? 1 : x==1 ? 0 : x, py=y==0 ? 1 : y==1 ? 0 : y;
            Check(Math.Abs((px-x0)*(y1-y0)-(py-y0)*(x1-x0))<.00005, "屏幕交点偏离射线");
        }
        Check(R.OnRing(9f,3f,1f) && !R.OnRing(0f,3f,1f) && !R.OnRing(12.5f,3f,1f) &&
            R.Stun(true)==.4f && R.Stun(false)==.8f,"鼓印边界和首领");
        Check(R.CanSwap(225,false,true,true,25,25) && !R.CanSwap(225.1f,false,true,true,25,25) &&
            !R.CanSwap(1,true,true,true,25,25) && !R.CanSwap(1,false,true,false,25,25) &&
            !R.CanSwap(1,false,false,true,25,25) && !R.CanSwap(1,false,true,true,24,25), "换位距离、敌我、遮挡与冷却");
        var coat=new MyriadCoat();
        coat.Wear(1);
        Check(!coat.Combat(12.999f,true) && !coat.Combat(13,true), "战斗中没有充能");
        Check(!coat.Combat(25,false) && coat.Combat(25,true) && !coat.Combat(25,true), "抵一枪，非子弹不浪费");
        coat.Remove();
        Check(!coat.Combat(99,true),"卸甲后残留");
        Check(R.Bell(false,true,625f) && !R.Bell(true,true,9f) && !R.Bell(false,false,3f) &&
            !R.Bell(false,true,625.1f), "铃声边界");
        Check(R.AlongInk(8,0,1,.5f,.98f) && !R.AlongInk(8.1f,0,1,.5f,.98f) &&
            !R.AlongInk(1,0,-1,.5f,.98f) && !R.AlongInk(3,.51f,1,.5f,.98f), "墨线长度、方向、横向偏差");
        var bead = new MyriadBead();
        int left=30, shots=0, bonus=0;
        float damage=0;
        while (left>0 && shots<100)
        {
            shots++;
            for (int pellet=0;pellet<8;pellet++) damage+=(bead.Ready?R.SeventhScale:1f)/8f;
            if (!bead.Fire()) left--; else bonus++;
        }
        Check(shots==34 && bonus==4 && Math.Abs(damage-36.4f)<.001f, "霰弹重复计数或最后一颗免费");
        for (int i=0;i<14;i++) { bead.Reset(); Check(!bead.Fire(), "换弹重数"); }
        Check(R.StackLimit(6,2,true,true)==12 && R.StackLimit(6,2,true,false)==6 &&
            R.StackLimit(6,9,false,true)==9 && R.StackLimit(6,4,false,true)==6 &&
            R.StackLimit(1,1,true,true)==1,"百斗匣超叠与耐久药");
        Console.WriteLine("Myriad gear PASS {0} crossings, ring, swap, coat, bell, ink, 30 paid / 34 shots, medicine", n);
    }
}
