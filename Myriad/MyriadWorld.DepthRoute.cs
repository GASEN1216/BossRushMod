using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        private static readonly int DepthFocus = Shader.PropertyToID("_MyriadDepthFocus");
        private static readonly int PeelId = Shader.PropertyToID("_MyriadPeel");
        private bool peeling;
        private bool lowerWell;

        private void SetWellShadows(bool lower)
        {
            if (lowerWell==lower) return;
            for (int i=0;i<MyriadGrid.Count;++i)
                ById[(int)MyriadDeck.Well,i].UseLowerShadow(lower);
            lowerWell=lower;
        }
        private float ledgeUntil, nextDepthCheck;
        private Vector3 depthAt;
        private ulong deepFloors;
        private readonly Dictionary<MyriadRoster.Post,Duty> underBridge=new Dictionary<MyriadRoster.Post,Duty>(2);

        // 巡线只取廊间已有的相邻步点。上层挪位或下层翻面后重选，平时复用两点。
        private struct Outlook
        {
            internal Vector2[] Top, Hall;
            internal Vector3 Near, Far;
            internal bool Found;
        }
        private readonly Outlook[] outlooks = new Outlook[MyriadGrid.Count];

        internal bool TerraceWalk(MyriadRoster.Post post,out Vector3 near,out Vector3 far)
        {
            near=far=default;
            var room=post.Home;
            if(Current!=MyriadDeck.Eaves || post.Slot.Post!=MyriadPost.Guard || post.Seat>=0 ||
                room.Deck!=MyriadDeck.Gallery || shifting || Traveling)return false;
            var top=Find(MyriadDeck.Eaves,room.Position);
            if(top==null || (top.Position-room.Position-Vector3.up*12).sqrMagnitude>.001f)return false;
            // 门前的头一趟保留原岗。多人同屋时，不把两名守卫引向同一条窄巷。
            if(room.Key=="hall17" && top.Front=="roof09" && post.Slot.Member==15)
                return EastWalk(room,out near,out far);
            if(First || post.Slot.Member==11 || post.Slot.Member==12 || post.Slot.Member==16)return false;
            ref Outlook view=ref outlooks[room.Id];
            if(view.Top!=top.Walk || view.Hall!=room.Walk)
            {
                view.Top=top.Walk;
                view.Hall=room.Walk;
                view.Found=PickOutlook(room,top,out view.Near,out view.Far);
            }
            near=view.Near;
            far=view.Far;
            return view.Found;
        }

        // 按普通游戏镜头从胸口向上投到檐面，水平约东 3 米、南 6 米。
        // 排除封板、桥中线及楼板本身，优先有两肩余量、从上面有路可走近的开口。
        // 仅用于选择巡逻意图，实际显隐仍由官方迷雾、深度和摄像机决定。
        private static bool OpenAbove(MyriadHouse top,Vector3 chest)
        {
            var q=chest+new Vector3(3.02f,0,-6.06f);
            float x=Mathf.Abs(q.x), z=Mathf.Abs(q.z);
            if(Mathf.Max(x,z)>12.85f || Mathf.Max(x,z)>9.5f && Mathf.Min(x,z)<top.LaneHalf+.42f)return false;
            if(x>10.02f || z>10.02f)return true;
            var p=top.Position+q;
            return !top.FloorBetween(p,p);
        }

        private static bool PickOutlook(MyriadHouse room,MyriadHouse top,out Vector3 near,out Vector3 far)
        {
            near=far=default;
            var walks=room.Walk;
            var heights=room.Surface;
            var edges=room.Edges;
            float best=0;
            for(int i=0;i<edges.Length;i+=2)
            {
                int u=edges[i],v=edges[i+1];
                Vector2 a=walks[u], b=walks[v];
                float length=(a-b).sqrMagnitude;
                if(length<3 || length>19 || Mathf.Abs(a.x)>8.5f || Mathf.Abs(a.y)>8.5f ||
                    Mathf.Abs(b.x)>8.5f || Mathf.Abs(b.y)>8.5f)continue;
                var start=new Vector3(a.x,heights==null?0:heights[u],a.y);
                var end=new Vector3(b.x,heights==null?0:heights[v],b.y);
                var mid=(start+end)*.5f;
                if(!OpenAbove(top,mid))continue;
                int sides=(OpenAbove(top,Vector3.Lerp(start,end,.18f))?1:0)+
                    (OpenAbove(top,Vector3.Lerp(start,end,.82f))?1:0);
                if(sides==0 || !room.FloorBetween(room.Position+start,room.Position+end))continue;
                var shoulder=new Vector3(.44f,0,.22f);
                int width=(OpenAbove(top,mid-shoulder)?1:0)+(OpenAbove(top,mid+shoulder)?1:0);
                float distance=12.25f;
                var m=(a+b)*.5f;
                foreach(var step in top.Walk)
                {
                    float d=(m-step).sqrMagnitude;
                    if(d<distance)distance=d;
                }
                if(distance>=12.25f)continue;
                float score=3*sides+width+.09f*length-.22f*distance;
                if(score<=best)continue;
                best=score;
                near=start;
                far=end;
            }
            return best>0;
        }

        // 晒台东沿能望见下方穿堂东门内的窄巷。按 v23 实面复核过胸口、头与两肩。
        private static bool EastWalk(MyriadHouse room,out Vector3 near,out Vector3 far)
        {
            near=far=default;
            var walk=room.Walk;
            int first=-1,last=-1;
            for(int i=0;i<walk.Length;i++)
            {
                if((walk[i]-new Vector2(5.4f,0)).sqrMagnitude<.001f)first=i;
                if((walk[i]-new Vector2(7,-2)).sqrMagnitude<.001f)last=i;
            }
            if(first<0 || last<0)return false;
            var edges=room.Edges;
            for(int i=0;i<edges.Length;i+=2)
            {
                if(!(edges[i]==first && edges[i+1]==last || edges[i]==last && edges[i+1]==first))continue;
                var y=room.Surface;
                near=new Vector3(walk[first].x,y==null?0:y[first],walk[first].y);
                far=new Vector3(walk[last].x,y==null?0:y[last],walk[last].y);
                return room.FloorBetween(room.Position+near,room.Position+far);
            }
            return false;
        }

        // 临时借过来的下层守屋人可以从井口看见，但不应把本层的隔墙红网格画到上层楼板。
        // 仅摘掉原生模型末尾的透视材质。归还时检查原始引用，避免覆盖换装和死亡时的新材质。
        private sealed partial class Duty
        {
            private readonly struct BackLayer
            {
                internal readonly Renderer Draw;
                internal readonly Material[] All;
                internal readonly Mesh Source;
                internal readonly int Count;
                internal BackLayer(Renderer draw,Material[] all,int count)
                { Draw=draw; All=all; Count=count; Source=ModelMesh(draw); }
            }
            private List<BackLayer> backLayers;
            private List<Renderer> belowParts;
            private List<Material> belowMats;
            private static Mesh ModelMesh(Renderer r)
            {
                if (r is SkinnedMeshRenderer skin) return skin.sharedMesh;
                var filter=r.GetComponent<MeshFilter>();
                return filter ? filter.sharedMesh : null;
            }

            internal void HideBelow()
            {
                var actor=Post.Actor;
                if (!actor || !actor.characterModel) return;
                // 名册刷新也复看延迟挂上的装备。只为实际出现的附加材质留还原表。
                if (belowParts==null) belowParts=new List<Renderer>(32);
                if (belowMats==null) belowMats=new List<Material>(4);
                actor.characterModel.GetComponentsInChildren(true,belowParts);
                foreach (var draw in belowParts)
                {
                    if (!(draw is SkinnedMeshRenderer) && !(draw is MeshRenderer)) continue;
                    draw.GetSharedMaterials(belowMats);
                    int keep=belowMats.Count;
                    while (keep>0 && belowMats[keep-1] && belowMats[keep-1].shader &&
                           belowMats[keep-1].shader.name=="CharacterShowBack") --keep;
                    if (keep==belowMats.Count || keep==0) continue;
                    var mats=belowMats.ToArray();
                    if (backLayers==null) backLayers=new List<BackLayer>();
                    for(int i=backLayers.Count-1;i>=0;--i)
                        if(!backLayers[i].Draw || backLayers[i].Draw==draw)backLayers.RemoveAt(i);
                    backLayers.Add(new BackLayer(draw,mats,keep));
                    var solid=new Material[keep];
                    Array.Copy(mats,solid,keep);
                    draw.sharedMaterials=solid;
                }
            }

            internal void RestoreBelow()
            {
                if (backLayers==null) return;
                foreach (var layer in backLayers)
                {
                    if (!layer.Draw || ModelMesh(layer.Draw)!=layer.Source) continue;
                    var now=layer.Draw.sharedMaterials;
                    if (now.Length!=layer.Count) continue;
                    int i=0;
                    while (i<now.Length && now[i]==layer.All[i]) ++i;
                    if (i==now.Length) layer.Draw.sharedMaterials=layer.All;
                }
                backLayers=null;
            }
        }

        // 观景口只借用下一层真实的守屋人。用本层寻路在房内巡行，切回该层再交还原来的行为树。
        internal void UnderBridge(MyriadRoster.Post post, bool patrol)
        {
            bool found=underBridge.TryGetValue(post,out var duty);
            if (!patrol)
            {
                if (found)
                {
                    duty.RestoreBelow();
                    duty.Stop();
                    duty.Pace(0);
                    duty.Take(false);
                    underBridge.Remove(post);
                }
                return;
            }
            if (!found)
            {
                duty=new Duty(post);
                underBridge.Add(post,duty);
                duty.Stop();
                post.Actor.Trigger(false,false,true);
            }
            duty.HideBelow();
            duty.Take(true);
            post.AI.searchedEnemy=null;
            post.AI.aimTarget=null;
            post.Tracking=false;
            if (!Navigation.Ready || Tenants.Frozen(post.Home) || shifting || Traveling || showUntil>Time.time) return;
            var room=post.Home;
            var local=post.Actor.transform.position-room.Position;
            if (TerraceWalk(post,out var near,out var far))
            {
                if(duty.Room==null)
                {
                    duty.Room=room;
                    duty.Pace(1.75f);
                    duty.Stop();
                    duty.Next=duty.Walk=0;
                    duty.Step=(local-near).sqrMagnitude<.6f ? 1:0;
                }
                if(duty.Moving && (Time.time>=duty.Ready || (local-duty.Target).sqrMagnitude<.42f))
                {
                    duty.Stop();
                    duty.Next=Time.time+.26f;
                }
                if(Time.time<duty.Next)return;
                if(!duty.Moving)
                {
                    duty.Target=(duty.Step++&1)==0 ? near:far;
                    duty.Ready=Time.time+5;
                    duty.Walk=0;
                }
                duty.Go(room.Position+duty.Target,false,1.4f);
                return;
            }
            if(duty.Room!=null)
            {
                duty.Room=null;
                duty.Stop();
                duty.Pace(0);
                duty.Next=duty.Walk=0;
            }
            if (duty.Moving && (Time.time>=duty.Ready || (local-duty.Target).sqrMagnitude<.6f))
            {
                duty.Stop();
                duty.Next=Time.time+1.1f;
            }
            if (Time.time<duty.Next) return;
            if (!duty.Moving)
            {
                int index=-1;
                float best=36;
                var walk=room.Walk;
                for (int i=0;i<walk.Length;i++)
                {
                    var p=walk[i];
                    if (Mathf.Abs(p.x)>8.5f || Mathf.Abs(p.y)>8.5f) continue;
                    float dist=(p.x-local.x)*(p.x-local.x)+(p.y-local.z)*(p.y-local.z);
                    if (dist<best) { best=dist; index=i; }
                }
                if (index<0) return;
                int picked=-1, count=0;
                var edges=room.Edges;
                for (int i=0;i<edges.Length;i+=2)
                {
                    int other=edges[i]==index ? edges[i+1] : edges[i+1]==index ? edges[i] : -1;
                    if (other<0 || Mathf.Abs(walk[other].x)>8.5f || Mathf.Abs(walk[other].y)>8.5f) continue;
                    ++count;
                    if ((post.Slot.Id+duty.Step)%count==0) picked=other;
                }
                if (picked<0) return;
                ++duty.Step;
                duty.Target=new Vector3(walk[picked].x,room.Surface==null ? 0 : room.Surface[picked],walk[picked].y);
                duty.Ready=Time.time+5;
            }
            duty.Go(room.Position+duty.Target,false,1.4f);
        }

        private Transform westRail;
        private BoxCollider westBlock;
        private float westRise;
        private bool westClosed;

        // 同 tools/myriad_span.py 两根原立柱之间的铜踏边。下层孤立时由踏边升栏，
        // 路接好再收回。只在收放的几帧更新这一件实体，碰撞与栏顶一起升降。
        private void AlignWestRail()
        {
            var ledge=ById[(int)MyriadDeck.Eaves,22];
            westClosed=Find(MyriadDeck.Gallery,ledge.Position).Doors==0;
            if(westRail)return;
            westRail=Utensil(ledge.Visual,"WestRail",Vector3.zero,g=>
            {
                g.Rail(0,.991f,0,.18f,.129f,1.606f,0x752E29);
                g.Rail(0,.89f,0,.143f,.073f,1.594f,0xBB713F);
                g.Rail(0,.27f,0,.135f,.086f,1.60f,0x512822);
                for(int s=-1;s<=1;s+=2)
                {
                    g.Rail(0,.58f,s*.40f,.071f,.61f,.05f,0x512822);
                    g.Rail(0,.991f,s*.704f,.192f,.14f,.073f,0xB67839,1);
                    g.Rail(0,.53f,s*.748f,.126f,1.03f,.087f,0x61211E);
                }
                g.Rail(0,.581f,0,.079f,.318f,.318f,0x943627,3,45);
                g.Rail(0,.581f,0,.087f,.216f,.216f,0xCE9145,1,45);
            });
            westBlock=MyriadHouse.Child(ledge.Body.transform,"WestRail",6).gameObject.AddComponent<BoxCollider>();
            SetWestRise(westClosed ? 1f : 0f);
        }

        private void SetWestRise(float t)
        {
            westRise=t;
            float height=1.06f*Mathf.SmoothStep(0,1,t);
            westRail.gameObject.SetActive(t>0);
            westRail.localPosition=new Vector3(-8.7f,height-1.06f,0);
            westBlock.enabled=t>0;
            westBlock.center=new Vector3(-8.7f,height*.5f,0);
            westBlock.size=new Vector3(.194f,Mathf.Max(.001f,height),1.60f);
        }

        // 只在本屋西侧实栏的 1.6 米缺口提供下落。吊起时两个侧翼仍各自连着本岸。
        private static bool WestLip(MyriadHouse house, Vector3 foot)
        {
            if (house == null || house.Front != "roof10") return false;
            var local = foot-house.Position;
            return local.x < -6.74f && local.x > -9.75f && Mathf.Abs(local.z) <= .65f &&
                local.y < .48f && local.y > -.58f;
        }

        // 只约束玩家选的捷径。掉下去的物件仍落到实板上，不因门碰巧关着就悬空。
        private MyriadHouse WestApproach(Vector3 foot)
        {
            var lower = Find(MyriadDeck.Gallery,foot);
            if (westRise > 0 || westClosed || lower == null || lower.Doors == 0) return null;
            for (int side = 1; side <= 8; side <<= 1)
            {
                if ((lower.Doors & side) == 0) continue;
                int next = Gallery.LinkedRoom(lower.Id,side);
                if (next < 0) continue;
                var other = Hall(next);
                int back = side <= 2 ? side << 2 : side >> 2;
                var axis = side == 1 ? Vector3.forward : side == 2 ? Vector3.right :
                    side == 4 ? Vector3.back : Vector3.left;
                if ((other.Doors & back) != 0 &&
                    (other.Position-lower.Position-axis*MyriadGrid.Pitch).sqrMagnitude < .01f) return lower;
            }
            return null;
        }

        private bool JumpWest(MyriadHouse house, bool walking)
        {
            if (Traveling || Current != MyriadDeck.Eaves || shifting || !Navigation.Ready || InCloset ||
                !Session || !Session.Ready || departed != 0) return false;
            var actor = CharacterMainControl.Main;
            if (!actor || !actor.Health || actor.Health.IsDead ||
                !(walking ? ledgeUntil>=Time.time : WestLip(house,actor.transform.position))) return false;
            Vector3 start = actor.transform.position;
            var lower = WestApproach(start);
            if (!WestLanding(lower,start,out var target)) return false;
            BeginRide(Ride.Fall,MyriadDeck.Gallery,target+Vector3.up*.038f);
            rider.RefreshInteractTarget();
            // 先越过瓦唇，低于梁底才向屋里收。不能沿旧逻辑把角色吸进主桥。
            shaft = house.Position + new Vector3(-9.23f, start.y-house.Position.y, 0);
            impulse = walking ? 0 : 4.25f;
            if (!walking) sounds.Play("V01", rider.transform);
            sounds.Play("V02", rider.transform);
            ledgeUntil = 0;
            return true;
        }

        // 不凭靠近栅栏判下落。要求上一步确实踩过缺口内的楼板，且现在脚底已无支撑。
        private void CheckWestStep(Vector3 p)
        {
            float goal=westClosed || shifting ? 1f : 0f;
            if (westRise != goal && westRail) SetWestRise(Mathf.MoveTowards(westRise,goal,Time.deltaTime*3.8f));
            if (Current != MyriadDeck.Eaves || Traveling || InCloset || plunge)
            {
                ledgeUntil = 0;
                return;
            }
            var home = ById[(int)MyriadDeck.Eaves,22];
            if (home == null) return;
            var q = p-home.Position;
            if (q.x > -6.65f || q.x < -11.8f || Mathf.Abs(q.z) > .82f || q.y > .8f)
            {
                ledgeUntil = 0;
                return;
            }
            if (q.x >= -8.8f && q.y > -.1f && Mathf.Abs(q.z)<.66f &&
                Physics.Raycast(p+Vector3.up*.19f,Vector3.down,out var support,.36f,1<<7,QueryTriggerInteraction.Ignore) &&
                support.rigidbody == home.Body)
            {
                ledgeUntil = Time.time+.6f;
                return;
            }
            if (q.x >= -8.8f || Time.time > ledgeUntil || q.y >= -.025f ||
                Physics.Raycast(p+Vector3.up*.12f,Vector3.down,.27f,1<<7,QueryTriggerInteraction.Ignore)) return;
            // 大步或低帧下胶囊中心可能已经越过栏外。这里仍由上一帧在缺口内的实地记录作准。
            if (JumpWest(home,true)) return;
            if (q.y > -.32f && !shifting) return;
            CharacterMainControl.Main.SetPosition(home.Position + new Vector3(-7.3f,.05f,0));
            ledgeUntil = 0;
        }

        internal static bool WestLanding(MyriadHouse lower, Vector3 origin, out Vector3 at)
        {
            at = default;
            if (lower == null || lower.Deck != MyriadDeck.Gallery) return false;
            // 下方房号、物件和门板随鼓拍变化。只认本格内侧、脚下有实体且头顶没有横梁的节点。
            var probe = origin;
            probe.y = lower.Position.y;
            float best = 36.01f;
            var walk=lower.Walk;
            var surface=lower.Surface;
            for(int i=0;i<walk.Length;i++)
            {
                var node=walk[i];
                if (Mathf.Abs(node.x) > 8.5f || Mathf.Abs(node.y) > 8.5f) continue;
                var q = lower.Position + new Vector3(node.x,surface==null?0:surface[i],node.y);
                float distance = (q-probe).sqrMagnitude;
                if (distance >= best || !Physics.Raycast(q+Vector3.up*.55f, Vector3.down,out var hit,
                    .85f,1<<7,QueryTriggerInteraction.Ignore) || hit.rigidbody != lower.Body ||
                    Physics.CheckCapsule(hit.point+Vector3.up*.35f, hit.point+Vector3.up*4.35f, .32f,
                        lower.ObstacleLayers, QueryTriggerInteraction.Ignore)) continue;
                best = distance;
                at = hit.point;
            }
            return best < 36.01f;
        }

        // 取景随玩家走动和开镜变化，起拍后仍可整排加入。49 米外实楼在 farRoom 中完全褪去，
        // 加半格及三米接近余量即可覆盖极限瞄准。普通视野另留十五米供镜头跟随与檐角。
        private Vector2 VisibleRows(MyriadDeck deck, Vector3 p)
        {
            var span = new Vector2(38,38);
            var cam = GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
            const float limit = 49f + 12f + 3f;
            var full = new Vector2(limit,limit);
            if (Current == MyriadDeck.Tower) return Vector2.zero;
            var main = CharacterMainControl.Main;
            if (!cam || main && main.IsInAdsInput) return full;
            for (int corner=0;corner<4;++corner)
            {
                var ray = cam.ViewportPointToRay(new Vector3(corner&1,corner>>1,0));
                if (ray.direction.y >= -.001f) return full;
                var off = ray.GetPoint((Height(deck) - ray.origin.y) / ray.direction.y) - p;
                span.x = Mathf.Max(span.x, Mathf.Abs(off.x) + 12f + 15f);
                span.y = Mathf.Max(span.y, Mathf.Abs(off.z) + 12f + 15f);
            }
            return Vector2.Min(span, full);
        }

        // 檐上可透过天井、廊间缝隙看到真实井底。远楼留在实楼之下，近层只在淡出末端以外回收。
        private void UpdateDepth(Vector3 player, bool force)
        {
            Library.Material.SetVector(DepthFocus, Current == MyriadDeck.Tower || InCloset ? Vector4.zero :
                // w=0 关闭远排处理，1 为正常照明，1 到 2 为楼里由亮到暗的过程。
                new Vector4(player.x, Height(Current), player.z, 1f+(Sight==null?0:Sight.Level)));
            // 按脚点相对上层地板的高度收起整个近景，再交出远景。升斗与抓绳逆行时沿同一路径恢复。
            bool transit = (ride == Ride.Fall || ride == Ride.Pulled) && fromDeck != MyriadDeck.Well && Current == fromDeck ||
                ride == Ride.Hoist && Current == MyriadDeck.Gallery;
            float floor = Height(Current), down = floor-player.y;
            // 抓绳、升斗与坠井开始就恢复原投影，换层时不在镜头前切换投影精度。
            SetWellShadows(Current==MyriadDeck.Gallery && !Traveling && !InCloset && down<.35f);
            if (transit && down>.035f && !InCloset)
            {
                float far = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.35f,ride==Ride.Hoist ? 5.65f : 6.8f,down));
                float near = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.035f,1.42f,down));
                Library.Material.SetVector(PeelId,new Vector4(floor,far,near,1));
                peeling = true;
            }
            else if (peeling)
            {
                Library.Material.SetVector(PeelId,Vector4.zero);
                peeling = false;
            }
            if (Current != MyriadDeck.Eaves || InCloset) return;
            bool sliding = shifting && moving == MyriadDeck.Well;
            if (!force && !sliding && Time.time < nextDepthCheck && (depthAt-player).sqrMagnitude < 4) return;
            depthAt = player;
            nextDepthCheck = Time.time + .16f;
            for (int i=0;i<48;++i)
            {
                var room = ById[(int)MyriadDeck.Well,i];
                var relative = room.Position - player;
                float x = Mathf.Max(0, Mathf.Abs(relative.x)-12.25f);
                float z = Mathf.Max(0, Mathf.Abs(relative.z)-12.25f);
                ulong bit = 1UL<<i;
                bool active = (deepFloors & bit) != 0;
                bool visible = x*x + z*z < (active ? 55*55 : 52*52);
                if (!force && visible == active) continue;
                if (visible) deepFloors |= bit;
                else deepFloors &= ~bit;
                room.Visible(visible);
            }
        }
    }
}
