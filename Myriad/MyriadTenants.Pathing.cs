using System;
using Pathfinding;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadTenants
    {
        // 官方某些巡逻节点给的是相对原点的地面位置 (x,0,z)。修正必须在主线程、A* 入队之前做。
        // 斗台两侧节点很近，单纯按欧氏距离吸附起点会让追兵逆着薄墙走。只考虑能直达的节点。
        private void StartPath(Guest g,Pathfinding.Path request)
        {
            var path=request as ABPath;
            if (disposed || path==null || !g.Target || g.Drop!=null) return;
            var house=HouseAt(g.Target.position) ?? g.House;
            if (house==null) return;
            path.nnConstraint.graphMask=navigation.Mask(house.Deck);
            var end=path.originalEndPoint;
            if (Mathf.Abs(end.y)<.5f)
            {
                if (end.sqrMagnitude<24*24 && g.AI) end+=g.AI.patrolPosition;
                end.y=house.Position.y;
                path.originalEndPoint=path.endPoint=end;
            }
            path.startPoint=Approach(house,g.Target.position);
            var target=HouseAt(end);
            // 巡逻任务也可能在黑板中保留上一圈的寻路终点。只换到同层同一格的等价副本。
            if (target==null && Deck(end)==(int)house.Deck)
            {
                int w=house.Deck==MyriadDeck.Tower?4:8, h=house.Deck==MyriadDeck.Tower?4:6;
                Vector3 near=end;
                near.x+=Mathf.Round((player.x-end.x)/(w*24f))*(w*24);
                near.z+=Mathf.Round((player.z-end.z)/(h*24f))*(h*24);
                for (int n=0; n<9 && target==null; ++n)
                {
                    int i=(4+n)%9;
                    Vector3 copy=near+new Vector3((i%3-1)*w*24,0,(i/3-1)*h*24);
                    target=HouseAt(copy);
                    if (target!=null) end=copy;
                }
            }
            g.Request=path.pathID;
            if (target==null || target.Deck!=house.Deck || Mathf.Abs(end.y-target.Position.y)>=6f)
            {
                // 搭升降机或下坠中的目标不在本层。跟班等落地重绑，不向另一层或空格投影。
                g.Goal=path.originalEndPoint=path.endPoint=path.startPoint;
                return;
            }
            // 本机 ABPath.Prepare 实际取 originalEndPoint。保留真正脚点仅供末段通视后追近。
            g.Goal=end;
            path.originalEndPoint=path.endPoint=Approach(target,end);
            // 两个房间都在本层，但收桥或错排可能让目的房暂时不可达。只在这种长程请求上
            // 允许 A* 从起点连通域取最近等待点。每条 Path 独立，保留 graphMask、区域和通行约束。
            var finder=AstarPath.active;
            if (finder && path.nnConstraint is PathNNConstraint && path.nnConstraint.constrainArea &&
                (path.endPoint-path.startPoint).sqrMagnitude>=finder.maxNearestNodeDistanceSqr)
                path.nnConstraint.constrainDistance=false;
        }

        private static Vector3 Approach(MyriadHouse house,Vector3 from)
        {
            from.y=house.Position.y;
            float best=36;
            var pick=from;
            var walk=house.Walk;
            var ports=house.Ports;
            var surface=house.Surface;
            for (int i=0;i<walk.Length;i++)
            {
                var p=walk[i];
                Vector3 point=house.Position+new Vector3(p.x,surface==null?0:surface[i],p.y);
                Vector3 d=point-from;
                float dist=d.sqrMagnitude;
                if (dist>=best) continue;
                int port=Array.IndexOf(ports,i);
                if (port>=0 && (house.Doors&(1<<port))==0 || !Supported(house,from,point)) continue;
                if (dist>.01f && Physics.CapsuleCast(from+Vector3.up*.35f,from+Vector3.up*1.36f,.26f,
                    d.normalized,Mathf.Sqrt(dist),house.ObstacleLayers,QueryTriggerInteraction.Ignore)) continue;
                best=dist;
                pick=point;
            }
            return pick;
        }

        // 官方射击走位会横移，未必沿着刚算出的折线。只给站立的非玩家角色保留半径，
        // 不在世界里添挡子弹、拦手雷或拦住玩家主动跳下的隐形墙。
        private static void KeepBridgeFeet(Guest g,MyriadHouse room)
        {
            var foot=g.Target.position;
            var local=foot-room.Position;
            bool east=Mathf.Abs(local.x)>Mathf.Abs(local.z);
            float along=east?local.x:local.z;
            if(Mathf.Abs(along)<9.92f || local.y>.55f || local.y<-.6f)return;
            int door=east?(along>0?2:8):(along>0?1:4);
            if((room.Doors&door)==0)return;
            float side=east?local.z:local.x;
            float safe=room.WidthAt(door)-.4f;
            if(Mathf.Abs(side)<=safe)return;
            // 已从别处落到远离桥面的空中，不把角色穿过墙挪进桥中。
            if(Mathf.Abs(side)>safe+1.9f)return;
            var delta=Mathf.Sign(side)*safe-side;
            if(east)foot.z+=delta;else foot.x+=delta;
            foot.y=Mathf.Max(foot.y,room.Position.y+.015f);
            if(g.Mover && g.Mover.rigidbody)
                g.Mover.SetPositionAndRotation(foot,g.Target.rotation,false);
            else g.Actor.SetPosition(foot);
        }

        // 两端都在屋内的短斜线也可能擦过门角。求该段落在桥面上的区间，
        // 只有区间两端都在当前桥的有效净宽内，且进出屋均有连续楼板，才可省略 A* 转角。
        private static bool AcrossLane(MyriadHouse room,int positive,int negative,float start,float end,float left,float right)
        {
            if(start>end)return AcrossLane(room,positive,negative,end,start,right,left);
            if(start>-10f && end<10f)return true;
            int side=end>=10f?positive:negative;
            if((room.Doors&side)==0)return false;
            float edge=side==positive?12:-12;
            float a=left,b=right;
            if(start<edge-2f)a=Mathf.Lerp(left,right,(edge-2f-start)/(end-start));
            if(end>edge+2f)b=Mathf.Lerp(left,right,(edge+2f-start)/(end-start));
            float half=room.WidthAt(side)-.4f;
            return Mathf.Abs(a)<=half && Mathf.Abs(b)<=half;
        }

        private static bool Supported(MyriadHouse room,Vector3 from,Vector3 to)
        {
            if(room==null)return false;
            Vector3 a=from-room.Position,b=to-room.Position;
            if(!AcrossLane(room,2,8,a.x,b.x,a.z,b.z) || !AcrossLane(room,1,4,a.z,b.z,a.x,b.x) ||
                !room.FloorBetween(from,to))return false;
            if(Mathf.Max(Mathf.Abs(b.x),Mathf.Abs(b.z))<14f)return true;
            var other=Current?.HouseAt(to);
            return other!=null && other.Deck==room.Deck && other.FloorBetween(from,to);
        }

        // AI_PathControl.OnPathComplete 每次重置到第 0 点。来路的吸附点若落在脚后，
        // 追兵会在门前一遍遍减速、折返。等官方修饰器全部跑完，只跳过身体能直达的前缀。
        // 检查同层半径 5.21 米内的烘焙短边；半桥外侧不得抄近路走到没有地板的地方。
        private static void TrimApproach(Guest g,Pathfinding.Path path)
        {
            if (!g.Route || !(path is ABPath) || path.error || !g.Target || g.Drop!=null) return;
            var points=path.vectorPath;
            if (points==null || path.path==null || path.path.Count==0) return;
            // 原版平滑器按普通导航面裁掉角点，可能把两侧门洞拉成穿窗斜线。
            // 用本层 PointGraph 真实节点复原所有门、桥、桌角；只在最后一条直达段补回目标脚点。
            points.Clear();
            foreach (var node in path.path) points.Add((Vector3)node.position);
            var goal=g.Request==path.pathID ? g.Goal : ((ABPath)path).originalEndPoint;
            var last=points[points.Count-1];
            if (Mathf.Abs(goal.y-last.y)<.6f)
            {
                goal.y=last.y;
                var tail=goal-last;
                var endRoom=Current?.HouseAt(last);
                if (tail.sqrMagnitude>.15f*.15f && tail.sqrMagnitude<5.21f*5.21f && Supported(endRoom,last,goal) &&
                    !Physics.CapsuleCast(last+Vector3.up*.35f,last+Vector3.up*1.36f,.31f,
                        tail.normalized,tail.magnitude,endRoom.ObstacleLayers,QueryTriggerInteraction.Ignore))
                    points.Add(goal);
            }
            if (points.Count<2) return;
            var from=g.Target.position;
            var source=Current?.HouseAt(from) ?? g.House;
            int skip=0;
            for (int i=1;i<points.Count && i<=5;i++)
            {
                var point=points[i];
                Vector3 d=point-from;
                d.y=0;
                if (d.sqrMagnitude>5.21f*5.21f || Mathf.Abs(point.y-from.y)>.6f || !Supported(source,from,point)) break;
                if (d.sqrMagnitude>.0025f && Physics.CapsuleCast(from+Vector3.up*.34f,from+Vector3.up*1.35f,.33f,
                    d.normalized,d.magnitude,source.ObstacleLayers,QueryTriggerInteraction.Ignore)) break;
                skip=i;
            }
            if (skip>0) points.RemoveRange(0,skip);
        }
    }
}
