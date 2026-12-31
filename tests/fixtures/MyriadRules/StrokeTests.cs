using System;
using BossRush;
using Page = BossRush.MyriadStrokePage;

internal static class StrokeTests
{
    internal static void Run()
    {
        var page = new Page();
        // 先让灯过门，再把同一横借给门眼，最后归还。手上的笔不能复制或覆盖。
        Program.Check(page.Write(Page.Flame,'灭') && !page.Write(Page.Eye,'目'),"添过的横不能重用");
        Program.Check(page.Write(Page.Flame,'火') && !page.Write(Page.Watch,'二') &&
            page.Write(Page.Eye,'目') && page.Write(Page.Eye,'日') && page.Shelf(Page.Bar),"黑板借笔");
        Program.Check(!page.Write(Page.Watch,'一') && page.Write(Page.Watch,'二') &&
            !page.Shelf(Page.Bar) && page.Held==Page.Bar,"一次只能借一横，不能挤走原笔");
        Program.Check(page.Write(Page.Puppet,'未') && !page.Write(Page.Puppet,'末') &&
            page.Write(Page.Puppet,'木') && page.Write(Page.Puppet,'本') && page.Write(Page.Puppet,'木') &&
            page.Write(Page.Watch,'三') && !page.Returned,"改笔位置必须先擦，木偶三种写法只算一块牌");
        Program.Check(page.Write(Page.Drawer,'白') && page.Write(Page.Drawer,'自') &&
            !page.Write(Page.Drawer,'百') && page.Write(Page.Drawer,'白') && page.Write(Page.Drawer,'百'),"白斗借笔还原");

        page = new Page();
        foreach(int slot in new[]{Page.Flame,Page.Eye,Page.Puppet,Page.Gate,Page.Shadow})
        {
            char before=page[slot];
            Program.Check(page.Write(slot,Page.Forms[slot][1]) && page.Write(slot,before) && !page.Returned,"借笔还没归位");
        }
        Program.Check(page.Shelf(Page.Bar) && page.Returned,"同一笔走五块字牌再还");

        // 给旧字暂存一竖，再从眼睛拿一横。当前笔的位置是谜面的一部分。
        page = new Page();
        Program.Check(page.Write(Page.Eye,'目') && page.Shelf(Page.Upright) &&
            page.Write(Page.Loom,'旧') && page.Write(Page.Loom,'日') && !page.Write(Page.Loom,'旦') &&
            page.Shelf(Page.Upright) && page.Write(Page.Eye,'日') && page.Write(Page.Loom,'旦') &&
            page.Shelf(Page.Upright) && page.Write(Page.Loom,'早'),"蓝帘改时");
        Program.Check(page.Write(Page.Loom,'旦') && page.Shelf(Page.Upright) &&
            page.Write(Page.Loom,'日') && page.Write(Page.Gate,'间') && page.Shelf(Page.Upright) &&
            page.Write(Page.Gate,'闸'),"同一竖不能同时留在闸和早");
        Program.Check(page.Shelf(Page.Slash) && page.Write(Page.Shadow,'白') && page.Write(Page.Bird,'乌') &&
            !page.Write(Page.Shadow,'自') && page.Write(Page.Bird,'鸟'),"点不能冒充横");

        // 随机往返，每次逆操作必须准确回到先前局面，坏输入不得推进版本。
        var random=new Random(1231);
        var seen=new System.Collections.Generic.HashSet<string>();
        int changes=0;
        for(int i=0;i<15000;i++)
        {
            int slot=random.Next(Page.Count), pos=random.Next(Page.Forms[slot].Length);
            var next=Page.Forms[slot][pos];
            char old=page[slot]; int held=page.Held, rev=page.Revision;
            if (page.Write(slot,next))
            {
                seen.Add(slot.ToString()+next);
                ++changes;
                Program.Check(page.Write(slot,old) && page.Held==held && page.Write(slot,next),"逆笔回滚");
            }
            else Program.Check(page.Held==held && page[slot]==old && page.Revision==rev,"拒绝落笔仍保持原状");
            if(i%4==0)page.Shelf(page.Held==0?random.Next(1,5):page.Held);
        }
        Program.Check(changes>500 && seen.Count==29,"所有字形都应可达");
        Console.WriteLine("改字往返 "+changes+" 次，走完 "+seen.Count+" 个字形");
    }
}
