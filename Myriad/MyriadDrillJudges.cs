#if BOSSRUSH_DEV || MYRIAD_JUDGE_TEST
using System;

namespace BossRush
{
    internal static class MyriadDrillJudges
    {
        #region 纯判据
        internal static bool Assembly(int eaves,int hall,int well,int tower,int stable,int anchored,int masks,
            out string metrics,out string reason)
        {
            metrics="rooms="+eaves+"/"+hall+"/"+well+"/"+tower+" stable="+stable+" graph="+anchored+" masks="+masks;
            bool ok=eaves==28 && hall==48 && well==48 && tower==16 && stable==140 && anchored==140 && masks==4;
            reason=ok ? "" : "rooms_or_navigation";
            return ok;
        }

        internal static bool Roster(int posts,int names,int active,int queued,int assigned,
            out string metrics,out string reason)
        {
            metrics="posts="+posts+" names="+names+" active="+active+" queued="+queued+" assigned="+assigned;
            bool ok=posts==111 && names==12 && active>=0 && active<=16 && queued>=0 && queued<=1 && assigned==posts;
            reason=ok ? "" : "post_or_cap";
            return ok;
        }

        internal static bool Board(int moves,int reversed,int requested,int delivered,
            out string metrics,out string reason)
        {
            metrics="moves="+moves+" inverse="+reversed+" front_door="+delivered+"/"+requested;
            bool ok=moves==112 && reversed==moves && requested==94 && delivered==requested;
            reason=ok ? "" : "row_or_door";
            return ok;
        }
        #endregion

        // 固定玩家所在格，只移动目标屋的排。离门最近的几何位置还要有双方能开的相对门。
        internal static bool Door(MyriadGrid board,int player,int target)
        {
            for (int side=1;side<=8;side<<=1)
                if (board.LinkedRoom(player,side)==target) return true;
            return false;
        }

        internal static MyriadShift[] Bring(MyriadGrid board,int player,int target,bool requireDoor=true)
        {
            if ((uint)player>=48 || (uint)target>=48 || player==target) return null;
            if (Door(board,player,target)) return Array.Empty<MyriadShift>();
            int fixedCell=board.CellOf(player),source=board.CellOf(target);
            var arrived=new int[48];
            var via=new MyriadShift[48];
            var queue=new int[48];
            int start=0,end=1;
            queue[0]=source;
            arrived[source]=source+1;
            while (start<end)
            {
                int cell=queue[start++];
                for (int side=1;side<=8;side<<=1)
                {
                    int back=side<4?side<<2:side>>2;
                    if ((board.Doors(player)&side)==0 || requireDoor && (board.Doors(target)&back)==0 ||
                        MyriadGrid.Neighbor(fixedCell,side)!=cell) continue;
                    int count=0;
                    for (int i=cell;i!=source;i=arrived[i]-1) ++count;
                    var result=new MyriadShift[count];
                    for (int i=cell;i!=source;i=arrived[i]-1) result[--count]=via[i];
                    return result;
                }
                for (int axis=0;axis<2;axis++)
                    for (int step=-2;step<=2;step++)
                    {
                        if (step==0) continue;
                        var move=new MyriadShift(axis==0,axis==0?cell/8:cell%8,step);
                        if (move.Destination(fixedCell)!=fixedCell) continue;
                        int next=move.Destination(cell);
                        if (arrived[next]!=0) continue;
                        arrived[next]=cell+1;
                        via[next]=move;
                        queue[end++]=next;
                    }
            }
            return null;
        }
    }
}
#endif
