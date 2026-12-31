using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadSession
    {
        internal MyriadWorld ActiveHouses { get { return closed ? null : houses; } }
    }

    internal sealed partial class MyriadHouse
    {
        // 快递台吸附在寻路点上。用两种柜体的并集外框，再加 .54 米通行净空。
        // 距离很近的斜边也会擦过柜角，须连同点一起检查。
        internal bool CounterRoute(Vector3 offset, bool install)
        {
            if (lockedWalk!=null) return false;
            const float x=1.41f,z=1.14f;
            var center=new Vector2(offset.x,offset.z);
            ConstrainWalk(p => Mathf.Abs(p.x-center.x)<=x && Mathf.Abs(p.y-center.y)<=z, (a,b) =>
            {
                a-=center; b-=center;
                if (Mathf.Min(a.x,b.x)>x || Mathf.Max(a.x,b.x)<-x ||
                    Mathf.Min(a.y,b.y)>z || Mathf.Max(a.y,b.y)<-z) return false;
                return Mathf.Abs(a.x*b.y-a.y*b.x)<=x*Mathf.Abs(b.y-a.y)+z*Mathf.Abs(b.x-a.x);
            });
            bool keep=false;
            try
            {
                if(!RoutesConnected()) return false;
                keep=install;
                return true;
            }
            finally { if(!keep) RestoreWalk(); }
        }

        private bool RoutesConnected()
        {
            for(int i=0;i<4;++i)
                if(kit.Ports[i]>=0 && lockedPorts[i]<0) return false;
            // 连同没有门的支路一起检查，避免刷怪点被分割成孤岛。
            var seen=new bool[lockedWalk.Length];
            if(seen.Length<2) return false;
            seen[0]=true;
            int count=1;
            for(int last=0;last<count;)
            {
                last=count;
                for(int j=0;j<lockedEdges.Length;j+=2)
                {
                    int a=lockedEdges[j],b=lockedEdges[j+1];
                    if(seen[a]==seen[b]) continue;
                    seen[a]=seen[b]=true;
                    ++count;
                }
            }
            return count==seen.Length;
        }

        // 用晶簇模型最高投影半径 1.013 米向上取整，加 .54 米脚点余量。
        // 只在生长、敲碎或风痕消散时按本屋所有晶簇的并集重算。试放失败须留住旧图。
        internal const float CrystalSize=1.02f;
        private static bool CutsCrystal(Vector2[] sites,Vector2 a,Vector2 b)
        {
            const float clearance=CrystalSize+.54f;
            var delta=b-a;
            float length=delta.sqrMagnitude;
            foreach(var site in sites)
            {
                float t=length>0 ? Mathf.Clamp01(Vector2.Dot(site-a,delta)/length) : 0f;
                if ((a+delta*t-site).sqrMagnitude<=clearance*clearance) return true;
            }
            return false;
        }

        internal bool CrystalRoute(List<StormSurgeCluster> placed,Vector2? extra,bool install)
        {
            if (lockedWalk!=null && placed==null) return false;
            int n=placed==null ? 0 : placed.Count;
            var sites=new Vector2[n+(extra.HasValue?1:0)];
            for(int i=0;i<n;++i)
            {
                if(!placed[i] || !placed[i].Standing) return false;
                Vector3 v=placed[i].transform.position-Position;
                sites[i]=new Vector2(v.x,v.z);
                if(extra.HasValue && (extra.Value-sites[i]).sqrMagnitude<16f) return false;
            }
            if(extra.HasValue) sites[n]=extra.Value;
            var old=lockedWalk;
            var surface=lockedSurface;
            var edges=lockedEdges;
            var ports=lockedPorts;
            bool keep=false;
            try
            {
                ConstrainWalk(p=>CutsCrystal(sites,p,p),(a,b)=>CutsCrystal(sites,a,b));
                if(!RoutesConnected()) return false;
                keep=install;
                return true;
            }
            finally
            {
                if(!keep)
                {
                    lockedWalk=old; lockedSurface=surface;
                    lockedEdges=edges; lockedPorts=ports;
                }
            }
        }
    }

    internal sealed partial class MyriadWorld
    {
        private readonly Dictionary<MyriadHouse,Transform> counters=new Dictionary<MyriadHouse,Transform>();

        private void ReleaseCounterRoutes()
        {
            if(crystals.Count!=0 && !Traveling && Settled)
                ReleaseCrystalRoutes();
            if (counters.Count==0 || Traveling || !Settled) return;
            MyriadHouse empty=null;
            foreach(var pair in counters)
                if(!pair.Value) { empty=pair.Key; break; }
            if(empty==null) return;
            empty.RestoreWalk();
            counters.Remove(empty);
            Navigation.Refresh();
        }
        private BestiaryCatalogData visitorCatalog;
        private BestiaryBiome visitorMap;
        private readonly MyriadHouse[] visitHomes=new MyriadHouse[BestiaryCatalog.MaxHauntsPerBiome];
        private readonly Vector3[] visitOffsets=new Vector3[BestiaryCatalog.MaxHauntsPerBiome];

        internal static MyriadWorld Visit
        {
            get
            {
                var session=MyriadSession.RecoveryScope;
                return session ? session.ActiveHouses : null;
            }
        }

        // 怪件柜台要留出整条檐路和门槛。脚下是桥、坑口、相邻楼板或将要滑走的空格都不落柜。
        internal static bool AllowsCounter(Vector3 point)
        {
            var world=Visit;
            if (world==null) return true;
            if (world.disposed || world.shifting || world.Traveling || world.InCloset || world.Current==MyriadDeck.Tower)
                return false;
            var home=world.Find(world.Current,point);
            if (home==null || !home.Root) return false;
            Vector3 local=point-home.Position;
            float x=Mathf.Abs(local.x), z=Mathf.Abs(local.z);
            return Mathf.Abs(local.y)<.25f && Mathf.Max(x,z)<8.55f && Mathf.Min(x,z)>home.LaneHalf+1.41f &&
                !world.TowerMoving && world.Navigation!=null && world.Navigation.Ready &&
                home!=world.courtyard && home!=world.store && home.Front!="hall39" &&
                world.AdventureFloor(point,.87f,.6f) && home.CounterRoute(local,false);
        }

        // 找到实际承托楼板才绑定。以房屋根为父节点，鼓变与四向换边时位置和实体碰撞同帧更新。
        internal static void FollowDeck(Transform item, Transform fallback, bool counter=false)
        {
            var world=Visit;
            if (world==null || world.disposed || !item) return;
            var room=world.Find(world.Current,item.position);
            Vector3 local=room!=null ? item.position-room.Position : Vector3.up*100f;
            bool grounded=room!=null && room.Root && Mathf.Abs(local.y)<.8f &&
                Mathf.Max(Mathf.Abs(local.x),Mathf.Abs(local.z))<=12.01f;
            item.SetParent(grounded ? room.Root : fallback,true);
            if(!counter || !grounded) return;
            if(!room.CounterRoute(local,true))
                throw new InvalidOperationException("Myriad counter no longer fits "+room.Key);
            try
            {
                world.counters.Add(room,item);
                world.Navigation.Refresh();
            }
            catch
            {
                room.RestoreWalk();
                world.counters.Remove(room);
                throw;
            }
        }

        // 试验台和拟态箱需要整块承托面。先验房号，再验实体地板，不能把另一层、可收半桥
        // 或同一房间的远端副本当成落地。只在放置和锁定扑跳时做多点查询。
        internal bool AdventureReady
        {
            get { return !disposed && !Traveling && !InCloset && Current!=MyriadDeck.Tower &&
                !(shifting && moving==Current); }
        }
        internal bool AdventureActive(Transform anchor)
        {
            return AdventureReady && anchor && Mathf.Abs(anchor.position.y-Height(Current))<.25f;
        }
        internal Transform AdventureFloor(Vector3 point,float halfX,float halfZ)
        {
            if(!AdventureReady)return null;
            var room=Find(Current,point);
            if(room==null || !room.Root || !room.Body || room.Front=="roof10" || room.Front=="roof12" ||
                room.Front=="hall08" || Current==MyriadDeck.Gallery && room.Id>=24 && room.Id<30)return null;
            var local=point-room.Position;
            if(Mathf.Abs(local.y)>.25f || Mathf.Abs(local.x)+halfX>9.35f || Mathf.Abs(local.z)+halfZ>9.35f)return null;
            Vector3 side=Vector3.right*halfX;
            for(int z=-1;z<=1;++z)
            {
                var p=point+Vector3.forward*(halfZ*z);
                if(!room.FloorBetween(p-side,p+side))return null;
                for(int x=-1;x<=1;++x)
                {
                    RaycastHit hit;
                    if(!Physics.Raycast(p+side*x+Vector3.up*.4f,Vector3.down,out hit,.8f,1<<7,QueryTriggerInteraction.Ignore) ||
                        hit.rigidbody!=room.Body || Mathf.Abs(hit.point.y-point.y)>.08f)return null;
                }
            }
            return room.Root;
        }

        internal static bool OnRoof
        {
            get
            {
                var world=Visit;
                return world!=null && !world.disposed && world.Current==MyriadDeck.Eaves &&
                    !world.Traveling && !world.InCloset && world.Navigation!=null;
            }
        }

        private readonly Dictionary<MyriadHouse,List<StormSurgeCluster>> crystals=
            new Dictionary<MyriadHouse,List<StormSurgeCluster>>();

        internal bool CrystalReady
        {
            get { return OnRoof && !shifting && !TowerMoving && Navigation.Ready; }
        }

        // 檐上行走点间距常为 2.7 米。晶簇可以落在节点旁边，保留到原图节点 1.2 米内
        // 的正式寻路终点校验，同时让开门口、中线、吊桥、换面四角院和檐门路牌。
        internal bool CrystalPoint(Vector3 raw,Vector3 center,out Vector3 spot)
        {
            spot=default(Vector3);
            if(!CrystalReady) return false;
            var home=Find(MyriadDeck.Eaves,raw);
            if(home==null || home==courtyard || home.Front=="roof08" || home.Front=="roof10" ||
                home.Front=="roof12" || counters.ContainsKey(home)) return false;
            const float half=MyriadHouse.CrystalSize;
            crystals.TryGetValue(home,out var group);
            float best=float.PositiveInfinity;
            int blocking=home.ObstacleLayers | Duckov.Utilities.GameplayDataSettings.Layers.damageReceiverLayerMask.value;
            foreach(Vector2 node in home.Walk)
            {
                var nearby=home.Position+new Vector3(node.x,0,node.y);
                if((nearby-raw).sqrMagnitude>16f) continue;
                for(int i=0;i<13;++i)
                {
                    var shift=i<9 ? new Vector2((i%3-1)*.8f,(i/3-1)*.8f) :
                        (i<11 ? Vector2.right : Vector2.up)*((i&1)==0 ? 1.14f : -1.14f);
                    var local=node+shift;
                    if(Mathf.Min(Mathf.Abs(local.x),Mathf.Abs(local.y))<1.68f) continue;
                    var p=home.Position+new Vector3(local.x,0,local.y);
                    float score=(p-raw).sqrMagnitude;
                    if(score>=best || score>7.29f) continue;
                    float d=(p-center).sqrMagnitude;
                    if(d<9f || d>49f) continue;
                    if(Physics.CheckBox(p+Vector3.up*.82f,new Vector3(half,.79f,half),
                        Quaternion.identity,blocking,QueryTriggerInteraction.Collide) ||
                        !AdventureFloor(p,half,half) || !home.CrystalRoute(group,local,false)) continue;
                    spot=p;
                    best=score;
                }
            }
            return !float.IsInfinity(best);
        }

        internal bool BindCrystal(MyriadHouse home,StormSurgeCluster cluster)
        {
            if(!CrystalReady || !cluster || home==null || home.Deck!=MyriadDeck.Eaves ||
                home==courtyard || counters.ContainsKey(home)) return false;
            crystals.TryGetValue(home,out var group);
            var local=cluster.transform.position-home.Position;
            if(!home.CrystalRoute(group,new Vector2(local.x,local.z),true))return false;
            if(group==null) crystals.Add(home,group=new List<StormSurgeCluster>(2));
            group.Add(cluster);
            try { Navigation.Refresh(); }
            catch
            {
                group.RemoveAt(group.Count-1);
                if(group.Count==0) { home.RestoreWalk(); crystals.Remove(home); }
                else home.CrystalRoute(group,null,true);
                throw;
            }
            return true;
        }

        private void ReleaseCrystalRoutes()
        {
            MyriadHouse empty=null;
            bool dirty=false;
            foreach(var pair in crystals)
            {
                var group=pair.Value;
                int before=group.Count;
                for(int i=before-1;i>=0;--i)
                    if(!group[i] || !group[i].Standing) group.RemoveAt(i);
                if(before==group.Count) continue;
                if(group.Count==0)
                {
                    empty=pair.Key;
                    empty.RestoreWalk();
                    dirty=true;
                    break;
                }
                // 若复开单点形成孤岛，保留前一张仍连通的图，等余簇消散再全开。
                if(pair.Key.CrystalRoute(group,null,true)) dirty=true;
            }
            if(empty!=null) crystals.Remove(empty);
            if(dirty) Navigation.Refresh();
        }

        // 固定落在檐上。不能从屋脊的缺口吸到廊间，也不能把远处空格吸回最近的瓦片。
        internal static bool RoofPoint(Vector3 desired,float radius,out Vector3 point)
        {
            point=default(Vector3);
            var world=Visit;
            if(!OnRoof)return false;
            desired.y=Height(MyriadDeck.Eaves);
            if(!world.Navigation.TryNearest(MyriadDeck.Eaves,desired,radius,out point))return false;
            var delta=point-desired;
            return delta.x*delta.x+delta.z*delta.z<=radius*radius && Mathf.Abs(delta.y)<1f
                && Physics.Raycast(point+Vector3.up,Vector3.down,1.6f,1<<7,QueryTriggerInteraction.Ignore);
        }

        // 只接受原檐格，异步生成期间已换层、房间缺失或位置被阻塞时交还刷怪器正常撤销。
        internal static bool PlaceVisitor(CharacterMainControl actor,Vector3 requested)
        {
            var world=Visit;
            if(!actor || !OnRoof || world.Tenants==null)return false;
            var home=world.Find(MyriadDeck.Eaves,requested);
            if(home==null)return false;
            var projected=NearestCopy(requested,home.Position);
            Vector3 ground;
            if(!RoofPoint(projected,2.5f,out ground) || world.Find(MyriadDeck.Eaves,ground)!=home)return false;
            var at=actor.transform.position;
            var rise=Mathf.Clamp(at.y-ground.y,.04f,1.5f);
            if((at-ground).sqrMagnitude>2.25f || at.y<ground.y || world.Find(MyriadDeck.Eaves,at)!=home)
                actor.SetPosition(ground+Vector3.up*rise);
            return true;
        }

        internal static bool BindVisitor(BestiaryMember visitor)
        {
            var world=Visit;
            return visitor && OnRoof && world.Tenants!=null && world.Tenants.AdmitVisitor(visitor);
        }

        private void InstallVisitors()
        {
            visitorCatalog=BestiaryData.Catalog;
            if(visitorCatalog==null || BestiaryRuntimeModule.Current==null)return;
            var config=visitorCatalog.VisitorFor(MyriadRaidScene.SceneId) ??
                BestiaryCatalog.BuiltIn().VisitorFor(MyriadRaidScene.SceneId);
            var ambient=config.GetObject("ambient");
            var habitat=config.GetObject("habitat");
            var ids=new HashSet<string>(StringComparer.Ordinal);
            foreach(var id in config.GetArray("families"))ids.Add(id.AsString(""));
            var pool=new List<BestiaryFamily>();
            foreach(var family in visitorCatalog.Families)
            {
                if(!ids.Contains(family.Id) || family.Slot==BestiarySlot.Lair ||
                    family.Slot==BestiarySlot.Event || family.Slot==BestiarySlot.Mimic) continue;
                pool.Add(family.Visit(config.GetFloat("rareFactor",.5f),config.GetFloat("eliteFactor",.5f)));
            }
            visitorMap=new BestiaryBiome
            {
                Id="Myriad",Scene=MyriadRaidScene.SceneId,NameCN="万间",NameEN="The Myriad",
                Tier=config.GetInt("tier",3),AliveCap=ambient?.GetInt("aliveCap",6)??6,
                NearbyHostileCap=ambient?.GetInt("nearbyHostileCap",10)??10,FirstDelay=20,
                RingMin=25,RingMax=55,RecallDistance=95,LootBudget=999,SurgeLootBudget=999,
                SurgeAliveBonus=ambient?.GetInt("surgeAliveBonus",2)??2,
                HabitatCount=habitat?.GetInt("count",5)??5,HabitatSizeMin=habitat?.GetInt("sizeMin",3)??3,
                HabitatSizeMax=habitat?.GetInt("sizeMax",4)??4,HabitatRadius=habitat?.GetFloat("radius",8f)??8f
            };
            for(int id=0;id<48;++id)
            {
                var home=ById[(int)MyriadDeck.Eaves,id];
                if(home==null || home.Front=="roof08" || home.Front=="roof10")continue;
                Vector3 p;
                if(!RoofPoint(home.Position,6f,out p))continue;
                int i=visitorMap.Haunts.Count;
                visitHomes[i]=home;
                visitOffsets[i]=p-home.Position;
                visitorMap.Haunts.Add(new BestiaryHauntSite {Id="myriad_roof_"+id,X=p.x,Y=p.y,Z=p.z});
            }
            if(pool.Count==0 || visitorMap.Haunts.Count<visitorMap.HabitatCount)
            {
                Debug.LogWarning("[Myriad] No usable roof visitor pool: sites="+visitorMap.Haunts.Count+" families="+pool.Count);
                return;
            }
            visitorCatalog.Visitors.Clear();
            visitorCatalog.Visitors.AddRange(pool);
            visitorCatalog.Visiting=visitorMap;
            Debug.Log("[Myriad] VISITORS families="+pool.Count+" roofs="+visitorMap.Haunts.Count);
        }

        internal void SyncRoofs(List<BestiaryPoint> points)
        {
            if(points==null || visitorMap==null || points.Count!=visitorMap.Haunts.Count)return;
            for(int i=0;i<points.Count;++i)points[i].Position=visitHomes[i].Position+visitOffsets[i];
        }

        private void ReleaseVisitors()
        {
            crystals.Clear();
            Tenants?.ShowVisitors(false);
            if(visitorMap!=null && visitorCatalog!=null && visitorCatalog.Visiting==visitorMap)
            {
                visitorCatalog.Visiting=null;
                visitorCatalog.Visitors.Clear();
            }
            visitorCatalog=null;
            visitorMap=null;
        }
    }
}
