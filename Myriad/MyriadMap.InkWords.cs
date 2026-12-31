using S = BossRush.MyriadStrokePage;

namespace BossRush
{
    internal sealed partial class MyriadMap
    {
        private static string StrokeName(int k)
        {
            switch(k)
            {
                case S.Bar: return B("横","bar");
                case S.Upright: return B("竖","post");
                case S.Slash: return B("撇","slash");
                case S.Dot: return B("点","dot");
                default: return "";
            }
        }

        private static string SignName(int i)
        {
            switch(i)
            {
                case S.Flame:return B("滚灯","Lantern");
                case S.Eye:return B("门眼","Watcher");
                case S.Gate:return B("门心","Door");
                case S.Watch:return B("三更","Watch");
                case S.Puppet:return B("木头人","Puppets");
                case S.Drawer:return B("百斗先生","Drawers");
                case S.Shadow:return B("影戏","Shadows");
                case S.Bird:return B("鸟房","Aviary");
                case S.Loom:return B("蓝帘","Blue curtain");
                default:return B("住户","Tenant");
            }
        }

        private static string SignSite(int i)
        {
            switch(i)
            {
                case S.Flame: case S.Eye: return B("贴在脚下的门框上，挪屋也跟着走。","Acts at your frame. It travels with the room.");
                case S.Gate: return B("同层可隔空喊门。借日只在廊间。","Call from this floor. Borrow sun in the gallery.");
                case S.Loom: return B("织房踩三次织机，到布廊北边试。","Step on the loom three times. Try the north curtain.");
                case S.Tenant: return B("门神认户籍，守屋人看门槛。","The twins read the register. Guards watch the frame.");
                case S.Shadow:return B("日、目、自、白可以绕一整圈。","Sun, eye, self and blank form a loop.");
                case S.Puppet:return B("先擦回木，再选横写在哪里。","Restore wood before moving the bar.");
                default:return B("这一趟有效。擦掉的笔可以带去别处。","Lasts this trip. You can reuse a stroke elsewhere.");
            }
        }

        private static string Lesson(int i,char c)
        {
            switch(i)
            {
                case S.Flame:return c=='火'?B("滚灯要跑两圈。先在火上添一横，灯过门就熄。等它绕回来，再擦掉这一横。","A lantern runs two laps. Add a bar to douse it at the frame. Erase the bar before it returns to relight it."):
                    B("火熄了，灯还会滚。等滚灯匠绕到门那边，擦去顶上这一横。","The lamp keeps rolling without fire. Erase the top bar to relight it on its way back.");
                case S.Eye:return c=='日'?B("往日中间添一横，门就替你看住同屋的木头人。","Add a bar inside the sun. The frame watches wooden figures in its room for you."):
                    B("门睁开了眼。十三米以内，门框能直接看见的木头人停步。","The open eye stops wooden figures in clear sight within 13 m of the frame.");
                case S.Gate:return c=='问'?B("贴好门框，向门里喊一声。三十二米内的守卫都能听到。","Place a frame and call through it. Guards within 32 m can hear."):
                    c=='间'?B("借纸上的日头，晒开门框所在普通屋的暗格。每趟一次，和真日头共用同一只箱。","Borrow sun once per run in an ordinary gallery room. It opens the real sun cache, with the same loot."):
                    B("敌弹和滚灯过门停 1.25 秒，随后继续向前。擦掉中竖可提前放行。","Enemy shots and lanterns pause for 1.25 s at the gate. Erase the post to release them early.");
                case S.Watch:return B("梆子响到第"+c+"下，三更就冲。想让他早一步冲过头，先看看门外有没有天井。",
                    "The Watchman charges after "+(c=='三'?"three knocks.":c=='二'?"two knocks.":"one knock.")+" Lure him past a shaft.");
                case S.Puppet:
                    if(c=='木')return B("盯住就停，转身就追。一横落在哪里，木头人就按什么规矩走。","Look at them to stop them. The position of a bar changes their orders.");
                    if(c=='本')return B("横添在根部。打中牵线的木偶，伤害沿线传一部分给牵木头的。","Bar at the root. A hit on a tethered puppet sends part of the damage back to its master.");
                    if(c=='未')return B("短横在上。木头人最多攒 1.5 秒的脚步。攒满或擦回木，它们就会加速补追。","Short bar above. Puppets bank up to 1.5 s of steps. They speed up when full or when you erase the bar.");
                    return B("长横在上。木头人排队走，前面的先动，后面的慢上半拍。","Long bar above. The last puppet waits for the others to move.");
                case S.Drawer:return c=='百'?B("看哪只抽屉先探出一寸。擦掉百顶上的横，给他留一只空屉。","Watch for a drawer nudging out. Erase the top bar to leave him an empty one."):
                    c=='白'?B("白忙一场。空屉的招数压到下一屉。把横添进白里，让他自己尝尝。","A blank drawer saves its trap for the next one. Put a bar inside to turn the trap on him."):
                    B("自斗先生没抢过自己。让他亲手拉开这一屉，机关会反噬。","Let the Cabinet Master open the drawer himself. His trap backfires.");
                case S.Shadow:
                    if(c=='白')return B("幕布留白，影班主的影招失手。给白添一横，就能把自己的影子请回来。","Blank the stage to foil the shadow attack. Add a bar to summon your double.");
                    if(c=='自')return B("纸上留了一个你。站在门框附近转转身，再看门里的自己。","Leave a likeness at the frame. Turn nearby and watch your double.");
                    if(c=='目')return B("门里再开一只眼，能盯住木头人。顶上添撇，看看它学谁。","Another eye to watch the puppets. Add a slash on top and see who it copies.");
                    return B("日头下，影子照常跟人走。中间添横成目，头上添撇成白。","Normal shadows. A bar opens an eye. A slash above blanks the stage.");
                case S.Bird:return c=='鸟'?B("鸟有眼睛，屋里亮着。想借一个点，问问小雀。","The bird has an eye. Borrow its dot to darken the aviary."):
                    B("鸟房熄灯，叫声替你带路。把点还给鸟，灯就能再亮。","The aviary is dark. Listen for the guide bird. Restore the dot to restore the lights.");
                case S.Loom:
                    if(c=='旧')return B("蓝帘通向上一拍的住户。还没换过房就回原处，矮门仍然只走正门。","Visit the previous tenant. Before a shift this leads home. The Low Door stays sealed.");
                    if(c=='旦')return B("只看下一声自然鼓会送来哪一间。绞盘和手动挪屋会改写预告。","See who arrives on the next natural beat. A winch or manual shift can change the forecast.");
                    if(c=='早')return B("提前掀开下一间普通屋的暗格，每趟一次。东西留在那间屋里。","Reveal the next ordinary room's sun cache once per run. Collect it there.");
                    return B("蓝帘跟着原址。左边添竖找旧邻居，下面添横看下一拍。","Follow the loom's old address. Add a left post for its last tenant or a bottom bar for the next.");
                default:return c=='户'?B("门神靠两户合盾。擦掉上面那一点，看看楼里还认得几户。","Two tenants share a shield. Erase the dot above and see how many the house counts."):
                    B("门神少算一户。踏入门框避开守屋人六秒，开枪即破，隔二十四秒可再用。","Break the twins' shield. Enter the frame to hide from house guards for 6 s. Firing ends it. Ready every 24 s.");
            }
        }
        private static string InkResult(int slot,char c)
        {
            if (slot==S.Flame) return c=='灭'?B("先生批道「甚好，学会了救火。」试试把这一横擦回来。","Teacher approves. Now erase that bar and take it back.") :
                B("「……也学会放火了。」带着这横去门眼，给日添一笔。","And now, arson. Take the bar to Watcher and add it inside the sun.");
            if (slot==S.Eye && c=='目') return B("门睁开了眼。把门框贴在木头人看得见的地方。","The eye opens. Set the frame in sight of a puppet.");
            if (slot==S.Drawer && c=='自') return B("「谁在我名字上乱写字？」","Who has been scribbling on my name?");
            if (slot==S.Watch && c!='三') return B("梆子停了一下。「到底几更了？」","A pause in the knocking. What watch is it, anyway?");
            if (slot==S.Tenant && c=='尸') return B("账房划掉一个名字。还好，点还在你手里。","The clerk strikes out a name. You still have the dot.");
            return B("改好了。平安撤离，字帖就会记住这一笔。","Edited. Extract safely to keep the discovery in your copybook.");
        }
        private static string InkHint(int slot,S s)
        {
            if (slot==S.Flame && s.Revision==0) return B("第一课 · 手里有一横。添在火上，再擦下来送给门眼。","First lesson · Add your bar above fire, then erase it and lend it to the eye.");
            if (slot==S.Loom && s[slot]=='旧') return B("先擦去竖。把它放回笔架，腾出手再借横。","Erase the post and store it on the rack to free your hand for a bar.");
            return B("笔头只容一笔。下方是笔架，缺的笔也可以从别的字借。","Carry one stroke. Use the rack below or borrow a stroke from another sign.");
        }
    }
}
