using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace BossRush
{
    internal sealed partial class MyriadWorld : IDisposable
    {
        // 从南檐门向北读。横贯东西的通路与吊桥并行的晒台在桥吊起时仍连通。
        private static readonly int[] Roof = {
            -1,-1, 0, 8, 1,-1,-1,-1,
            -1, 9, 6, 0, 4, 2,-1,-1,
            -1,10,-1, 5,-1,-1, 3,-1,
             8, 2, 3, 7, 4, 5, 6, 8,
            -1, 1,-1, 2,-1, 9,12,-1,
            -1,-1, 5, 8, 6,11, 7,-1 };
        private static readonly int[] Front = {
             0, 1, 2, 3, 4, 5, 6, 7, 8, 9,10,11,12,13,14,15,
            16,17,18,19,20,21,22,23,16,16,16,16,16,16,
            24,25,26,27,28,36,37,36,37,36,29,30,31,32,38,38,39,40 };
        private static readonly int[] Tower = { 0,3,1,3, 3,1,0,2, 1,0,1,3, 2,3,3,0 };
        internal readonly MyriadGrid Gallery, Well = new MyriadGrid();
        private readonly MyriadStates states;
        internal readonly MyriadPattern Pattern;
        internal readonly MyriadKits Library;
        internal readonly MyriadLoot Loot;
        internal readonly Transform Root;
        internal readonly MyriadHouse[] Rooms = new MyriadHouse[140];
        internal readonly MyriadHouse[,] ById = new MyriadHouse[4,48];
        internal readonly MyriadStoryData Story;
        internal MyriadSession Session;
        internal readonly bool First;
        internal readonly Random Rng;
        internal MyriadNavigation Navigation;
        internal MyriadTenants Tenants;
        internal MyriadSounds sounds;
        internal MyriadEffects fx;
        internal MyriadDeck Current { get; private set; } = MyriadDeck.Eaves;
        private readonly Action<MyriadHouse,Vector3> transfer;
        private readonly int paperLayer;
        private int count, checkCursor, nextRoom;
        private bool disposed;
        internal int WrapCount { get; private set; }
        internal float MinDistance { get; private set; } = float.MaxValue;
        internal float LastMoveDistance { get; private set; }
        internal double LastBodyMs { get; private set; }
        internal double LastCargoMs { get; private set; }
        internal double LastMoveMs { get; private set; }

        internal MyriadWorld(Transform world, MyriadKits kits, MyriadPattern beat, MyriadStoryData story
#if BOSSRUSH_DEV
            ,int? layout=null
#endif
            )
        {
            transfer=Transfer;
            Library=kits;Pattern=beat;Story=story;First=!story.Arrived;
            int seed=First ? 1227 : Environment.TickCount;
#if BOSSRUSH_DEV
            if (layout.HasValue)
            {
                First=layout.Value==-1;
                seed=First?1227:layout.Value;
            }
#endif
            Rng=new Random(seed);
            Gallery=MyriadGrid.DealSafe(Rng,0,First);
            states=MyriadStateTable.Roll(Rng);
            paperLayer=LayerMask.NameToLayer("FowBlock");
            var layers=Duckov.Utilities.GameplayDataSettings.Layers;
            if(paperLayer<0 || (layers.fowBlockLayers.value & (1<<paperLayer))==0 ||
                ((layers.blockBulletLayers.value | layers.wallLayerMask.value)&(1<<paperLayer))!=0)
                throw new InvalidOperationException("Invalid paper occlusion layer");
            Root=MyriadHouse.Child(world,"Rooms");
            Loot=new MyriadLoot(seed,story.Seams==15,beat,states);
        }

        internal static float Height(MyriadDeck deck)
        {
            return deck==MyriadDeck.Tower ? 168f : 144f-12f*(int)deck;
        }

        // 装房与地图共用这张对照。按房型认现场，挪过排也不按新格号再猜一次。
        private static MyriadSite? SceneSite(string key)
        {
            if (key.StartsWith("hall", StringComparison.Ordinal))
                for(int i=0;i<9;++i)
                {
                    var g=MyriadStateTable.At((MyriadSite)i);
                    if(key=="hall"+g.Room.ToString("D2"))return g.Site;
                }
            switch(key)
            {
                case "roof09":return MyriadSite.Terrace;
                case "roof10":return MyriadSite.Bridge;
                case "well10":return MyriadSite.Gear;
                case "well00":case "well01":return MyriadSite.Store;
                case "tower00":case "tower01":return MyriadSite.TowerWindows;
                default:return null;
            }
        }

        private bool Alternative(string key)
        {
            var site=SceneSite(key);
            return site.HasValue && !states.Current(site.Value).Baseline;
        }

        internal int CellOf(MyriadDeck deck,int id)
        {
            if(deck==MyriadDeck.Gallery)return Gallery.CellOf(id);
            if(deck==MyriadDeck.Well)return Well.CellOf(id);
            if(deck==MyriadDeck.Tower)return towerCells[id];
            return id;
        }

        internal MyriadHouse AtCell(MyriadDeck deck,int cell)
        {
            var id=deck==MyriadDeck.Gallery ? Gallery.RoomAt(cell) : deck==MyriadDeck.Well ? Well.RoomAt(cell) :
                deck==MyriadDeck.Tower ? towerRooms[cell] : cell;
            return ById[(int)deck,id];
        }

        private readonly Vector2Int[] offset=new Vector2Int[4];

        internal int CellAt(MyriadDeck deck,Vector3 at)
        {
            int x=Mathf.FloorToInt(at.x/24f+.5f)-offset[(int)deck].x;
            int z=Mathf.FloorToInt(at.z/24f+.5f)-offset[(int)deck].y;
            return deck==MyriadDeck.Tower ? MyriadGrid.Wrap(x,4)+4*MyriadGrid.Wrap(z,4) : MyriadGrid.Cell(x,z);
        }

        internal MyriadHouse Find(MyriadDeck deck, Vector3 at)
        {
            return AtCell(deck,CellAt(deck,at));
        }

        private static Vector3 Center(MyriadDeck deck,int cell,Vector2Int origin)
        {
            int w=deck==MyriadDeck.Tower?4:8, h=deck==MyriadDeck.Tower?4:6;
            int x=MyriadGrid.Wrap(cell%w+origin.x+w/2,w)-w/2;
            int z=MyriadGrid.Wrap(cell/w+origin.y+h/2,h)-h/2;
            return new Vector3(x*24,Height(deck),z*24);
        }

        private void Add(MyriadDeck deck,int id,string prefix,int type)
        {
            string key=prefix+type.ToString("D2");
            string variant=Alternative(key) ? key+"_b" : key;
            var pos=Center(deck,CellOf(deck,id),offset[(int)deck]);
            var home=new MyriadHouse(Root,Library,deck,id,key,variant,pos,paperLayer);
            ById[(int)deck,id]=Rooms[count++]=home;
            if(First && deck==MyriadDeck.Gallery && Gallery.CellOf(id)==0)
                home.Lamps.GetComponent<MeshFilter>().sharedMesh=Library.MeshFor("hall40_lights");
            home.Visible(deck==MyriadDeck.Eaves || deck==MyriadDeck.Gallery);
            if(deck==MyriadDeck.Tower)home.Body.detectCollisions=false;
            Loot.Register(deck,id,key,home.Root);
        }

        private MyriadRoster arrivalRoster;
        private void OrientArrival()
        {
            arrivalRoster=new MyriadRoster(this);
            var gate=ById[(int)MyriadDeck.Eaves,0];
            if(!First)
            {
                float best=-1;
                foreach(var candidate in Rooms)
                {
                    if(candidate.Front!="roof08")continue;
                    float near=float.MaxValue;
                    foreach(var post in arrivalRoster.Posts)
                    {
                        if(post.Home.Deck!=MyriadDeck.Eaves)continue;
                        Vector3 v=post.Position-candidate.Position;
                        v.x=(float)MyriadGrid.Nearest(v.x,0,MyriadGrid.Width);
                        v.z=(float)MyriadGrid.Nearest(v.z,0,MyriadGrid.Height);
                        near=Mathf.Min(near,v.sqrMagnitude);
                    }
                    if(near>best){best=near;gate=candidate;}
                }
                // 录入物理和寻路图前把三层共同对准出生台，保留檐下的对应关系。
                var origin=new Vector2Int(-(gate.Id%8),-(gate.Id/8));
                offset[(int)MyriadDeck.Eaves]=offset[(int)MyriadDeck.Gallery]=offset[(int)MyriadDeck.Well]=origin;
                foreach(var room in Rooms)
                    if(room.Deck!=MyriadDeck.Tower)
                        room.Relocate(Center(room.Deck,CellOf(room.Deck,room.Id),origin));
                Debug.Log("[Myriad] ARRIVAL gate="+gate.Id+" nearest="+Mathf.Sqrt(best));
            }
            var anchor=MyriadHouse.Child(gate.Root,"TravelAnchor");
            anchor.localPosition=new Vector3(-6f,0,-5.5f);
            anchor.localRotation=Quaternion.LookRotation(new Vector3(6,0,-8));
            MyriadRuntimeModule.BindSignpost(anchor);
        }

        private void Connect(MyriadHouse room)
        {
            int mask=room.Mask;
            int cell=CellOf(room.Deck,room.Id);
            var grid=room.Deck==MyriadDeck.Gallery?Gallery:room.Deck==MyriadDeck.Well?Well:null;
            for(int side=1;side<=8;side<<=1)
            {
                if((mask&side)==0)continue;
                if(grid!=null)
                {
                    if(grid.LinkedRoom(room.Id,side)<0)mask&=~side;
                    continue;
                }
                if(room.Deck==MyriadDeck.Tower)continue;
                var other=AtCell(room.Deck,MyriadGrid.Neighbor(cell,side));
                int back=side<=2 ? side<<2 : side>>2;
                if(other==null || (other.Mask & back)==0)mask&=~side;
            }
            room.Link(mask);
        }

        internal IEnumerator Build()
        {
            sounds=new MyriadSounds(Root);
            for(int i=0;i<48;++i)
            {
                int index=Roof[(i%8+3)%8+8*(i/8)];
                if(index>=0)Add(MyriadDeck.Eaves,i,"roof",index);
                Add(MyriadDeck.Gallery,i,"hall",Front[i]);
                if(i>=24 && i<30)ById[(int)MyriadDeck.Gallery,i].PrepareFlip(TurnBack(i-24));
                Add(MyriadDeck.Well,i,"well",i<24 ? i%10 : 10+(i-24)%4);
                if(i<16)Add(MyriadDeck.Tower,i,"tower",Tower[i]);
                // 鼓楼装完、翻面屋开始前的四个装房帧。准备首次换边，不移动实体或排入工作项。
                if(i==16)MyriadNavigation.PrimeMethods(typeof(MyriadWorld),nameof(Wrap),nameof(CanTransfer),nameof(Transfer));
                if(i==18)MyriadNavigation.PrimeMethods(typeof(MyriadHouse),nameof(MyriadHouse.Relocate));
                if(i==20)MyriadTenants.PrimeMove();
                if(i==22)MyriadNavigation.PrimeMove();
                // 六间翻面屋共用三张背面。沿用装房分帧，每帧只合一张，避免首声鼓一起合网格并上传。
                if(i>=24 && i<30 && (i&1)==0)Library.Interior(Library.Get(TurnBack((i-24)/2)));
                if((i&1)==1)yield return null;
            }
            if(count!=Rooms.Length)throw new InvalidOperationException("Myriad room count "+count);
            OrientArrival();
            Loot.Seal();
            FitStore();
            foreach(var room in Rooms)
            {
                Connect(room);
                room.CheckChests();
            }
            int assembled=0;
            foreach (var room in Rooms)
            {
                room.PrepareCast();
                if ((++assembled & 15)==0) yield return null;
            }
            Library.FinishCasts();
            // 所有运动学刚体只在布楼结束时整体同步一次。
            Physics.SyncTransforms();
            Navigation=new MyriadNavigation(Rooms);
            Navigation.Build();
            InstallVisitors();
            Tenants=new MyriadTenants(Rooms,Navigation);
            Navigation.CanPublish=CanTransfer;
            PrepareCalico();
            InstallItems();
            fx=new MyriadEffects(Root,Library);
            InstallAtmosphere();
            BuildDistance();
            depthFirst=new MyriadDepthFirst(Rooms,Library.Material.shader);
            WatchLanternView(true);
            Debug.Log("[Myriad] HOUSES_READY rooms="+count+" boxes="+Loot.Count);
        }

        // 滑轨只占用被挪动或钉在原位的屋。其余屋的门和图已在收桥后发布，
        // 三秒内仍须逐帧换边。否则南北向奔跑会用光半圈仅有的 9 米余量。
        private bool OnTrack(MyriadHouse room)
        {
            return room.Deck==MyriadDeck.Tower ? TowerMoving : shifting && room.Deck==moving && held[room.Id];
        }

        // 鼓楼半圈仅 48 米。高倍镜在玩家迈步前就能照到对面，按当前取景边缘的中点
        // 提前找下一块。限制偏移以保护脚下至少六米，真正搬运仍须两端完全离屏。
        private static Vector3 TowerFocus(Vector3 player)
        {
            var cam=GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
            if(!cam)return player;
            var min=new Vector3(float.PositiveInfinity,0,float.PositiveInfinity);
            var max=-min;
            for(int i=0;i<4;i++)
            {
                var ray=cam.ViewportPointToRay(new Vector3(i&1,i>>1,0));
                if(ray.direction.y>=-.001f)return player;
                float floor=Height(MyriadDeck.Tower)-ray.origin.y;
                var foot=ray.GetPoint(floor/ray.direction.y);
                var top=ray.GetPoint((floor+7f)/ray.direction.y);
                min=Vector3.Min(min,Vector3.Min(foot,top));
                max=Vector3.Max(max,Vector3.Max(foot,top));
            }
            var offset=(min+max)*.5f-player;
            return player+new Vector3(Mathf.Clamp(offset.x,-30,30),0,Mathf.Clamp(offset.z,-30,30));
        }

        // 12 Hz 满镜反打可在一帧内越过 58 米，前后两间没有同时离屏的中间帧。
        // 等官方 LateUpdate 定镜后，只补上帧看不到、新一帧即将入画的那端。
        private Plane[] lastTowerView=new Plane[6], nextTowerView=new Plane[6];
        private bool watchingTower;
        private int towerViewFrame=-1;
        private Exception towerViewError;
        internal double LastTowerTurnMs { get; private set; }

        private void WatchTowerView(bool watch)
        {
            if(watchingTower==watch)return;
            watchingTower=watch;
            towerViewFrame=-1;
            if(watch)GameCamera.OnCameraPosUpdate+=TowerView;
            else GameCamera.OnCameraPosUpdate-=TowerView;
        }

        private void TowerView(GameCamera game,CharacterMainControl actor)
        {
            if(disposed || towerViewError!=null || Current!=MyriadDeck.Tower || !game || !game.renderCamera ||
                !actor || towerViewFrame==Time.frameCount)return;
            try
            {
                // 亮相的 1.5 秒里官方回调传入掌鼓人。保留连续视锥，近身保护始终按玩家脚点。
                if(actor!=CharacterMainControl.Main)
                {
                    if(!HoldingKeeper || game!=heldLens || actor!=keeperFocus || !oldFocus ||
                        oldFocus!=CharacterMainControl.Main)return;
                    FocusKeeper();
                    actor=oldFocus;
                }
                GeometryUtility.CalculateFrustumPlanes(game.renderCamera,nextTowerView);
                if(towerViewFrame==Time.frameCount-1 && !Traveling && !TowerMoving)
                    CatchTowerTurn(actor.transform.position);
                else if(towerViewFrame==Time.frameCount-1 && !Traveling && opCount>0)
                    AlignTowerTrack(actor.transform.position);
                var old=lastTowerView;
                lastTowerView=nextTowerView;
                nextTowerView=old;
                towerViewFrame=Time.frameCount;
            }
            catch(Exception error)
            {
                // 由下一次 Tick 走与其他地图故障相同的退场清理，不中断官方相机回调。
                towerViewError=error;
            }
        }

        private void CatchTowerTurn(Vector3 feet)
        {
            var focus=TowerFocus(feet);
            long beganAt=0;
            for(int i=0;i<16;++i)
            {
                var room=TowerAt(i);
                var from=room.Position;
                var to=new Vector3((float)MyriadGrid.Nearest(from.x,focus.x,96),from.y,
                    (float)MyriadGrid.Nearest(from.z,focus.z,96));
                if(to==from || !Tenants.CanTurnTower(room,to,feet,lastTowerView,nextTowerView))continue;
                if(beganAt==0)
                {
                    beganAt=System.Diagnostics.Stopwatch.GetTimestamp();
                    if(!Navigation.PrepareTower())return;
                    // 同帧早先提交的普通换边可能刚好已把这间补齐。
                    if(room.Position!=from || !Tenants.CanTurnTower(room,to,feet,lastTowerView,nextTowerView))
                    {
                        beganAt=0;
                        continue;
                    }
                }
                Transfer(room,to);
            }
            if(beganAt==0)return;
            Navigation.Refresh();
            LastTowerTurnMs=(System.Diagnostics.Stopwatch.GetTimestamp()-beganAt)*1000d/System.Diagnostics.Stopwatch.Frequency;
        }

        private bool CanTransfer(MyriadHouse room,Vector3 target)
        {
            var main=CharacterMainControl.Main;
            if(!main || OnTrack(room) || (Traveling && !PreparingLanding) || disposed)return false;
            var p=main.transform.position;
            if(room.Deck==MyriadDeck.Tower)
            {
                if(Current!=MyriadDeck.Tower)return false;
                // 排队后转身反瞄，取消不再属于当前镜头的旧请求。
                var delta=target-TowerFocus(p);
                if(Mathf.Max(Mathf.Abs(delta.x),Mathf.Abs(delta.z))>48f)return false;
            }
            else if(!(InCloset && p.y-room.Position.y>64f) &&
                (MyriadGrid.Gap(room.Position.x,room.Position.z,p.x,p.z)<50 ||
                 MyriadGrid.Gap(target.x,target.z,p.x,p.z)<50))return false;
            return Tenants.CanMove(room,target);
        }

        private void Transfer(MyriadHouse room,Vector3 target)
        {
            Vector3 old=room.Position;
            if((target-old).sqrMagnitude<.001f)return;
            var timer=System.Diagnostics.Stopwatch.GetTimestamp();
            wrapInterior=false;
            room.Relocate(target);
            var synced=System.Diagnostics.Stopwatch.GetTimestamp();
            Tenants.Move(room,old,target);
            LastBodyMs=(synced-timer)*1000d/System.Diagnostics.Stopwatch.Frequency;
            LastCargoMs=(System.Diagnostics.Stopwatch.GetTimestamp()-synced)*1000d/System.Diagnostics.Stopwatch.Frequency;
            var main=CharacterMainControl.Main;
            if(main)
            {
                Vector3 p=main.transform.position;
                float near=(float)Math.Min(MyriadGrid.Gap(old.x,old.z,p.x,p.z),
                    MyriadGrid.Gap(target.x,target.z,p.x,p.z));
                // 柜内的两间屋在主楼上方 88 米以外。按屋顶余量扣去 14 米，报告实际最小距离的下界。
                if(InCloset)near=Mathf.Max(near,p.y-old.y-14f);
                LastMoveDistance=near;
                MinDistance=Mathf.Min(MinDistance,near);
            }
            ++WrapCount;
            LastMoveMs=(System.Diagnostics.Stopwatch.GetTimestamp()-timer)*1000d/System.Diagnostics.Stopwatch.Frequency;
        }

        internal void ChangeFloor(MyriadDeck destination)
        {
            if(Current==destination)return;
            CancelToken();
            if(Current==MyriadDeck.Tower)LeaveTowerFloor();
            Enemies?.LeaveFloor(destination);
            Current=destination;
            WatchTowerView(destination==MyriadDeck.Tower);
            SetWellShadows(destination==MyriadDeck.Gallery && !Traveling && !InCloset);
            if(destination!=MyriadDeck.Eaves)Tenants.ShowVisitors(false);
            foreach(var home in Rooms)
            {
                int delta=(int)home.Deck-(int)destination;
                bool visible=home.Deck==destination || (destination!=MyriadDeck.Tower && home.Deck!=MyriadDeck.Tower && delta==1);
                home.Visible(visible);
                home.Body.detectCollisions=home.Deck==MyriadDeck.Tower ? destination==MyriadDeck.Tower :
                    destination!=MyriadDeck.Tower;
            }
            Tenants.ChangedFloor();
            if (destination == MyriadDeck.Eaves) UpdateDepth(CharacterMainControl.Main.transform.position,true);
            if(destination==MyriadDeck.Eaves)Tenants.ShowVisitors(true);
            TendWraiths();
            Navigation.Bind(Current,CharacterMainControl.Main);
        }

        // 所有主楼屋子都在最近圈时，下次只有跨出它们的公共区间才需要重新选房。
        // 只缓存完全没有待换边的静止局面，移排、换位、落点准备和鼓楼不走这个捷径。
        private bool wrapInterior;
        private float wrapWest,wrapEast,wrapSouth,wrapNorth;

        // 每帧只提交一间。12 Hz 跑步换一整排时，约 15 帧就会越过 51 米线。
        // 三层合计最多 24 间，先补正前方，再补两翼。不能按数组顺序让正前方排在最后。
        private void Wrap(Vector3 player, bool preparing=false)
        {
            if(!Navigation.Ready)return;
            int candidate=-1;
            float first=float.PositiveInfinity;
            Vector3 target=default(Vector3);
            bool small=Current==MyriadDeck.Tower;
            bool ordinary=!small && !preparing && !InCloset && !shifting;
            if(ordinary && wrapInterior && player.x>=wrapWest && player.x<=wrapEast &&
                player.z>=wrapSouth && player.z<=wrapNorth)return;
            wrapInterior=false;
            if(small)player=TowerFocus(player);
            int width=small?96:192, depth=small?96:144;
            float west=float.NegativeInfinity,east=float.PositiveInfinity,south=west,north=east;
            for(int k=0;k<count;++k)
            {
                int i=(nextRoom+k)%count;
                var home=Rooms[i];
                if((home.Deck==MyriadDeck.Tower)!=small || OnTrack(home))continue;
                Vector3 p=home.Position;
                float lag=Mathf.Max(Mathf.Abs(player.x-p.x)-width*.5f,Mathf.Abs(player.z-p.z)-depth*.5f);
                if(lag<=.032f)
                {
                    if(ordinary)
                    {
                        // 用略小于换边容差的范围，靠边时宁可提前重查一帧。
                        west=Math.Max(west,p.x-96.015625f);
                        east=Math.Min(east,p.x+96.015625f);
                        south=Math.Max(south,p.z-72.015625f);
                        north=Math.Min(north,p.z+72.015625f);
                    }
                    continue;
                }
                ordinary=false;
                double x=MyriadGrid.Nearest(p.x,player.x,width), z=MyriadGrid.Nearest(p.z,player.z,depth);
                float remaining=(float)MyriadGrid.Gap(x,z,player.x,player.z);
                // 跳井的落点可能在相邻瓦面。用落点确定缺哪间，用实际人物位置守距离。
                if(preparing)
                {
                    if(!LandingNeighbor(x,z,player))continue;
                }
                else if(InCloset)
                {
                    if(remaining>=51)continue;
                }
                else if(!small && (remaining<51 || MyriadGrid.Gap(p.x,p.z,player.x,player.z)<51))continue;
                float priority=remaining+(home.Deck==Current ? 0f:.01f);
                if(priority>=first)continue;
                Vector3 to=new Vector3((float)x,p.y,(float)z);
                if(!Tenants.CanMove(home,to))continue;
                candidate=i;
                first=priority;
                target=to;
            }
            if(ordinary)
            {
                wrapWest=west;wrapEast=east;wrapSouth=south;wrapNorth=north;
                wrapInterior=true;
            }
            if(candidate>=0 && Navigation.Queue(Rooms[candidate],target,transfer))
                nextRoom=(candidate+1)%count;
        }

        // 换位鼓一次最多跨 15 米，可能直接越过南北半圈仅 9 米的换边窗口。
        // 先搬终点不足 53 米的那几间，给 51 米线留跑动余量。此时距原站位
        // 最少 2*(72-12)-53-15 = 52 米，提交时仍逐间重查 50 米和住客。
        private CharacterMainControl exchangeTarget;
        private float exchangeUntil;
        private MyriadDeck exchangeDeck;

        private bool MissingEdge(Vector3 landing, out MyriadHouse room, out Vector3 to)
        {
            room=null;
            to=default(Vector3);
            double nearest=53;
            for(int i=0;i<count;i++)
            {
                var h=Rooms[i];
                if(h.Deck==MyriadDeck.Tower)continue;
                var at=h.Position;
                double x=MyriadGrid.Nearest(at.x,landing.x,MyriadGrid.Width);
                double z=MyriadGrid.Nearest(at.z,landing.z,MyriadGrid.Height);
                if(x==at.x && z==at.z)continue;
                double gap=MyriadGrid.Gap(x,z,landing.x,landing.z);
                if(gap>=nearest)continue;
                room=h;
                to=new Vector3((float)x,at.y,(float)z);
                nearest=gap;
            }
            return room!=null;
        }

        internal bool CanExchange(Vector3 from,Vector3 to)
        {
            // 纸窗挡视线但允许子弹穿透。换位要求目标可见，不能沿用子弹碰撞层。
            return !disposed && !Traveling && !shifting && !TowerMoving &&
                !Physics.Linecast(from+Vector3.up*1.1f,to+Vector3.up,1<<paperLayer,QueryTriggerInteraction.Ignore);
        }

        internal bool StageExchange(CharacterMainControl enemy,Vector3 landing)
        {
            if(Current==MyriadDeck.Tower || InCloset)return false;
            if(exchangeTarget)return true;
            // 先等在途的旧换边完成。只检查旧坐标可能把落点前方刚要用的房排搬走。
            if(Navigation.Ready && !MissingEdge(landing,out _,out _))return false;
            exchangeTarget=enemy;
            exchangeUntil=Time.time+1.5f;
            exchangeDeck=Current;
            return true;
        }

        private bool AdvanceExchange(Vector3 player)
        {
            var target=exchangeTarget;
            Vector3 landing=target ? target.transform.position : player;
            if(!target || Time.time>exchangeUntil || Current!=exchangeDeck || !CanExchange(player,landing) || InCloset ||
                !target.Health || target.Health.IsDead || (landing-player).sqrMagnitude>MyriadGearRules.SwapRange*MyriadGearRules.SwapRange)
            {
                exchangeTarget=null;
                MyriadItemRuntime.MissedSwap();
                return false;
            }
            if(!Navigation.Ready)return true;
            if(MissingEdge(landing,out var home,out var to))
            {
                if(Tenants.CanMove(home,to))Navigation.Queue(home,to,transfer);
                return true;
            }
            exchangeTarget=null;
            if(MyriadItemRuntime.TrySwapTo(BossRushItemIds.MyriadSwapDrum,target))return true;
            MyriadItemRuntime.MissedSwap();
            return false;
        }

        // 不干预抽板、升降和跳井。只接住已经跌穿本层的异常角色，保留日志供逐帧验收。
        private Vector3 RecoverFloor(Vector3 p)
        {
            if(Traveling || plunge || InCloset || p.y>=Height(Current)-3f || !Navigation.Ready)return p;
            var who=CharacterMainControl.Main;
            if(!who || !who.Health || who.Health.IsDead)return p;
            var search=p;
            search.y=Height(Current);
            Vector3 landing;
            if(!TrySupport(search,12f,out landing))
            {
                float nearest=float.PositiveInfinity;
                foreach(var room in Rooms)
                {
                    if(room.Deck!=Current)continue;
                    float d=(search-room.Position).sqrMagnitude;
                    if(d>=nearest || !TrySupport(room.Position,8f,out var center))continue;
                    landing=center;
                    nearest=d;
                }
                if(nearest==float.PositiveInfinity)return p;
            }
            Debug.LogWarning("[Myriad] OUT_OF_BOUNDS "+Current+" "+p+" -> "+landing);
            who.SetPosition(landing);
            return landing;
        }

        private bool TrySupport(Vector3 at,float radius,out Vector3 landing)
        {
            landing=default;
            if(!Navigation.TryNearest(Current,at,radius,out var node))return false;
            if(!Physics.Raycast(node+Vector3.up*.44f,Vector3.down,out var hit,.76f,1<<7,QueryTriggerInteraction.Ignore) ||
                Physics.CheckCapsule(node+Vector3.up*.36f,node+Vector3.up*1.46f,.31f,1<<6,QueryTriggerInteraction.Ignore))return false;
            landing=hit.point+Vector3.up*.05f;
            return true;
        }

        internal void Tick(Vector3 p)
        {
            if(disposed)return;
            if(towerViewError!=null)throw new InvalidOperationException("Myriad tower visibility update failed",towerViewError);
            CheckWestStep(p);
            p=RecoverFloor(p);
            CheckRide();
            if(Traveling)
            {
                TickRide();
                p=CharacterMainControl.Main.transform.position;
            }
            if(opCount>0)
            {
                if(Current==MyriadDeck.Tower)MoveTower(p);
                else if(Navigation.Ready)MoveTower(towerAnchor,true);
            }
            ReleaseCounterRoutes();
            RevealSkyline(p);
            CheckApproach(p);
            UpdateDistance(p);
            TickCompanion(p);
            Tenants.Tick(p);
            TickEnemies(p);
            TickItems(Time.deltaTime);
            TickClocks(p);
            UpdateDepth(p,false);
            TickRails(p);
            TickStore();
            TickPairs();
            TickJoins();
            TickPresentation();
            TickAtmosphere(p);
            TickSight(p);
            sounds.Tick(Current,Time.deltaTime);
            fx.Tick();
            Loot.Tick(p);
            for(int i=0;i<8;++i)
            {
                Rooms[checkCursor].CheckChests();
                if(++checkCursor>=count)checkCursor=0;
            }
            // 等待或刚完成换位时，原站位不能再触发反向换边。撤离仍在同一帧照常推进。
            if(ReferenceEquals(exchangeTarget,null) || !AdvanceExchange(p))
            {
                if(!Traveling && !InCloset && !TowerMoving)Wrap(p);
                else if(PreparingLanding && !shifting && !TowerMoving)
                    Wrap(arriveAt,true);
                else if(InCloset && !shifting && !Traveling && !TowerMoving && p.y>210f)
                {
                    if (inLoom) Wrap(LoomFocus(p));
                    else Wrap(ClosetExit(p.z>0 ? 1-innerId : innerId));
                }
            }
            TickExtraction();
            if(disposed)return;
            try { TickNight(p); }
            catch(Exception e) { HushNight(e); }
        }

        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            WatchLanternView(false);
            WatchTowerView(false);
            ReleaseDistantBatches();
            exchangeTarget=null;
            MyriadRuntimeModule.BindSignpost(null);
            EndVista();
            RestoreHaze();
            try { DisposeSight(); } catch(Exception e) { Debug.LogException(e); }
            try { DisposeNight(); } catch(Exception e) { Debug.LogException(e); }
            try { DisposeWords(); } catch(Exception e) { Debug.LogException(e); }
            try { ReleaseCompanion(); } catch(Exception e) { Debug.LogException(e); }
            try { DisposeRides(); } catch(Exception e) { Debug.LogException(e); }
            try { DisposePresentation(); } catch(Exception e) { Debug.LogException(e); }
            try { DisposePairs(); } catch(Exception e) { Debug.LogException(e); }
            try { DisposeItems(); } catch(Exception e) { Debug.LogException(e); }
            try { ClearEnemies(); } catch(Exception e) { Debug.LogException(e); }
            try { DisposeAtmosphere(); } catch(Exception e) { Debug.LogException(e); }
            try { fx?.Dispose(); } catch(Exception e) { Debug.LogException(e); }
            try { sounds?.Dispose(); } catch(Exception e) { Debug.LogException(e); }
            ReleaseVisitors();
            try { Navigation?.Dispose(); }
            finally
            {
                try { Tenants?.Dispose(); }
                finally
                {
                    Loot.Dispose();
                    if(Root)
                    {
                        Root.gameObject.SetActive(false);
                        Object.Destroy(Root.gameObject);
                    }
                }
            }
        }
    }
}
