using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Pathfinding;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 不把 AI、尸体箱、松散的拾取物改挂到房根。按脚下的格子登记，换边只处理这一间。
    /// 对外部系统生成的普通实体也提供 Register。已在屋根或碰撞根下的实体不能再平移一次。
    /// </summary>
    internal sealed partial class MyriadTenants : IDisposable
    {
        private sealed class Guest : IPathModifier
        {
            internal Transform Target;
            internal Rigidbody Body;
            internal CharacterMainControl Actor;
            internal ECM2.CharacterMovement Mover;
            internal AICharacterController AI;
            internal AI_PathControl Route;
            internal BossAIController Pause;
            internal MyriadHouse House;
            internal BestiaryMember Visitor;
            internal bool VisitorSleeping;
            internal Aim Patrol, Notice;
            internal uint Request;
            internal Vector3 Goal;
            internal bool Pinned, FindBody, Gone, Relocating, ResumeMotion;
            internal Vector3 PinnedFoot;
            internal float PreviousTurn;
            internal Seeker Seeker;
            internal OnPathDelegate Reposition;
            public int Order { get { return 10000; } }
            public void PreProcess(Pathfinding.Path path) { }
            public void Apply(Pathfinding.Path path) { TrimApproach(this,path); }
            internal Fall Drop;
            internal void Disconnect()
            {
                if (Seeker && Reposition!=null) Seeker.preProcessPath-=Reposition;
                if (Seeker) Seeker.DeregisterModifier(this);
                Seeker=null;
                Reposition=null;
            }
        }

        // 追兵能离开岗位跑几圈。记录目标自己的房号和局部点，不能把追兵当前房的位移加回出发点。
        private struct Aim
        {
            internal MyriadHouse Room;
            internal Vector3 Local, World;
        }
        private readonly List<Guest> agents=new List<Guest>(32);
        private void Observe(ref Aim aim,Vector3 value)
        {
            if (aim.Room!=null && value==aim.World) return;
            aim.Room=HouseAt(value);
            aim.World=value;
            if (aim.Room!=null) aim.Local=value-aim.Room.Position;
        }
        private void Observe(Guest g)
        {
            Observe(ref g.Patrol,g.AI.patrolPosition);
            Observe(ref g.Notice,sound(g.AI));
        }
        private static bool ShiftTarget(ref Aim aim,Vector3 actual,MyriadHouse room,Vector3 from)
        {
            if (actual!=aim.World || aim.Room==null)
            {
                // 这一帧刚由行为树写入。按搬家前的脚下位置判归属。
                var local=actual-from;
                if (local.y< -3 || local.y>=9 || local.x< -12 || local.x>=12 || local.z< -12 || local.z>=12)
                {
                    aim.Room=null;
                    return false;
                }
                aim.Room=room;
                aim.Local=local;
            }
            if (aim.Room!=room) return false;
            aim.World=room.Position+aim.Local;
            return true;
        }
        private void ShiftTargets(MyriadHouse room,Vector3 from)
        {
            foreach (var g in agents)
            {
                if (!g.AI) continue;
                if (ShiftTarget(ref g.Patrol,g.AI.patrolPosition,room,from)) g.AI.patrolPosition=g.Patrol.World;
                if (ShiftTarget(ref g.Notice,sound(g.AI),room,from)) sound(g.AI)=g.Notice.World;
                if (room.Deck==MyriadDeck.Eaves && g.Visitor)
                {
                    var member=g.Visitor;
                    ShiftVisitorPoint(ref member.Home,from,room.Position);
                    ShiftVisitorPoint(ref member.LastSeen,from,room.Position);
                    ShiftVisitorPoint(ref member.Destination,from,room.Position);
                    ShiftVisitorPoint(ref member.ThreatPosition,from,room.Position);
                }
            }
        }

        private static void ShiftVisitorPoint(ref Vector3 point,Vector3 from,Vector3 to)
        {
            var local=point-from;
            if (local.y>= -3 && local.y<9 && local.x>= -12 && local.x<12 && local.z>= -12 && local.z<12)
                point=to+local;
        }

        // 造人阶段的 OnEnable 可能在摆到正式落点之前执行。异步装配完成后显式登记，
        // 保证常规、窝群、精英和事件使用同一层遮罩和同一套房内拐点。
        internal bool AdmitVisitor(BestiaryMember visitor)
        {
            var actor=visitor.Character;
            Register(actor);
            Guest g;
            if (!actor || !tracked.TryGetValue(actor.transform,out g) || g.House==null ||
                g.House.Deck!=MyriadDeck.Eaves || !g.AI || !g.Route || !g.Seeker) return false;
            Cancel(g);
            navigation.Bind(MyriadDeck.Eaves,actor);
            g.AI.patrolPosition=actor.transform.position;
            sound(g.AI)=actor.transform.position;
            Observe(g);
            g.Visitor=visitor;
            return true;
        }

        internal void CollectEyes(List<AICharacterController> into)
        {
            foreach (var g in agents) if (g.AI && g.Actor && !g.Gone) into.Add(g.AI);
        }

        // 百兽志的本图生态只在檐上更新。收起时先取消在途寻路，保留实例、血量和屋号。
        // 在下层绕行时仍由 Move 带着已收起的成员换边，回到檐上重新绑定再启用。
        internal void ShowVisitors(bool show)
        {
            for (int i=agents.Count-1;i>=0;--i)
            {
                var g=agents[i];
                if (!g.Visitor || !g.Visitor.Alive || !g.Actor || g.Gone) continue;
                if (!show && g.Actor.gameObject.activeSelf)
                {
                    Cancel(g);
                    // 习性层的蓄力扑击按全局 Frame 结算，停掉角色后仍可能向楼下目标投一次寻路。
                    g.Visitor.RushPhase=0;
                    g.Visitor.RushTarget=null;
                    if (g.AI)
                    {
                        g.AI.searchedEnemy=null;
                        g.AI.aimTarget=null;
                        g.AI.noticed=false;
                    }
                    g.VisitorSleeping=true;
                    g.Actor.gameObject.SetActive(false);
                }
                else if (show && g.VisitorSleeping)
                {
                    navigation.Bind(MyriadDeck.Eaves,g.Actor);
                    g.VisitorSleeping=false;
                    g.Actor.gameObject.SetActive(true);
                }
            }
        }

        private sealed class Fall
        {
            internal MyriadHouse Landing;
            internal Vector3 From,Local;
            internal float Started;
            internal bool Loop, Dynamic;
            internal Vector3 Velocity,Spin;
        }

        private readonly MyriadNavigation navigation;
        private readonly Dictionary<Transform,Guest> tracked = new Dictionary<Transform,Guest>(192);
        private readonly List<Guest> guests = new List<Guest>(192);
        // AI 的 Resume 和 SetPosition 会同步触发 OnEnable，从而 Register/Assign 到另一间。
        // 访问快照保留此次操作开始时的成员，不迭代可能被重入修改的 List，逐帧复用容量。
        private readonly List<Guest> ticking=new List<Guest>(192), batch=new List<Guest>(32);
        private List<Guest> Snapshot(MyriadHouse room)
        {
            batch.Clear();
            var occupants=byRoom[room];
            if (occupants.Count>0) batch.AddRange(occupants);
            return batch;
        }
        private readonly Dictionary<Vector3Int,MyriadHouse> cells = new Dictionary<Vector3Int,MyriadHouse>(160);
        private readonly Dictionary<MyriadHouse,List<Guest>> byRoom = new Dictionary<MyriadHouse,List<Guest>>(160);
        private readonly HashSet<Transform> roots = new HashSet<Transform>();
        private readonly HashSet<MyriadHouse> frozen = new HashSet<MyriadHouse>();
        private readonly Plane[] planes = new Plane[6];
        private readonly Vector3[] origin = new Vector3[4];
        private readonly AccessTools.FieldRef<AICharacterController,Vector3> sound;
        private readonly FieldInfo backups, position;
        private PlayerPositionBackupManager recovery;
        private IBackupAccess historyAccess;
        private Vector3 player;
        private int lastDeck=-1, cameraFrame=-1;
        private bool disposed;
        internal static MyriadTenants Current { get; private set; }
        internal int Count { get { return tracked.Count; } }
        internal MyriadRoster Roster;
        internal Action<CharacterMainControl> Fallen { get; set; }
        internal bool Frozen(MyriadHouse room) { return frozen.Contains(room); }

        internal static void PrimeMove()
        {
            MyriadNavigation.PrimeMethods(typeof(MyriadTenants),nameof(CanMove),nameof(ClearOfPlayer),nameof(Move),
                nameof(ShiftTargets),nameof(ShiftTarget),nameof(ShiftVisitorPoint),nameof(Snapshot),nameof(Translate),
                nameof(Cancel),nameof(Forget),nameof(InsideBackup));
        }

        internal MyriadTenants(MyriadHouse[] rooms, MyriadNavigation navigation)
        {
            if (Current!=null) throw new InvalidOperationException("Myriad tenants still active");
            this.navigation=navigation;
            sound=AccessTools.FieldRefAccess<AICharacterController,Vector3>("noticeFromPos");
            backups=AccessTools.Field(typeof(PlayerPositionBackupManager),"backups");
            if (backups!=null && backups.FieldType.IsGenericType)
                position=AccessTools.Field(backups.FieldType.GetGenericArguments()[0],"position");
            if (position==null || position.FieldType!=typeof(Vector3))
                throw new InvalidOperationException("Myriad recovery history unavailable");
            // 官方条目是私有结构体。只在进图时按实际类型封闭泛型，换边不再用 IList 逐项装箱。
            Type entry=backups.FieldType.GetGenericArguments()[0];
            if (entry.IsValueType && backups.FieldType.GetGenericTypeDefinition()==typeof(List<>))
            {
                try
                {
                    Type reader=typeof(BackupAccess<>).MakeGenericType(entry);
                    historyAccess=(IBackupAccess)Activator.CreateInstance(reader,backups,position);
                }
                catch (Exception error) { UseHistoryFallback(error); }
            }
            MyriadNavigation.PrimeRemove(cells);
            // 装图时只读一次，提前找回退管理器并绑定实际的条目类型。未挂上时仍由 History 重试。
            History();
            if (historyAccess!=null)
                MyriadNavigation.PrimeMethods(historyAccess.GetType(),nameof(IBackupAccess.Read),nameof(IBackupAccess.Forget));
            foreach (var room in rooms)
            {
                if (room==null) continue;
                origin[(int)room.Deck]=room.Position;
                byRoom.Add(room,new List<Guest>(4));
                roots.Add(room.Root);
                roots.Add(room.Body.transform);
            }
            foreach (var room in rooms)
                if (room!=null) cells.Add(Cell((int)room.Deck,room.Position),room);
            Current=this;
            InteractablePickup.OnPickupSuccess+=Pickup;
            try
            {
                // 官方初始化或晚挂装配时可能已经存在实体；只在这里补一次，不在 Update 扫场景。
                foreach (var ai in UnityEngine.Object.FindObjectsOfType<AICharacterController>(true)) Register(ai.CharacterMainControl);
                foreach (var drop in UnityEngine.Object.FindObjectsOfType<InteractablePickup>(true)) Register(drop.transform);
                foreach (var box in UnityEngine.Object.FindObjectsOfType<InteractableLootbox>(true)) Register(box.transform);
                foreach (var grenade in UnityEngine.Object.FindObjectsOfType<Grenade>(true)) Register(grenade.transform);
                if (CharacterMainControl.Main) player=CharacterMainControl.Main.transform.position;
            }
            catch { Dispose(); throw; }
        }

        private int Deck(Vector3 at)
        {
            for (int i=0; i<4; ++i)
                if (at.y>=origin[i].y-3 && at.y<origin[i].y+9) return i;
            return -1;
        }

        private Vector3Int Cell(int deck, Vector3 at)
        {
            Vector3 v=at-origin[deck];
            return new Vector3Int(Mathf.FloorToInt(v.x/MyriadGrid.Pitch+.5f),deck,Mathf.FloorToInt(v.z/MyriadGrid.Pitch+.5f));
        }

        private MyriadHouse HouseAt(Vector3 at)
        {
            int deck=Deck(at);
            MyriadHouse room;
            if (deck<0) return null;
            var cell=Cell(deck,at);
            cells.TryGetValue(cell,out room);
            if (frozen.Count==0) return room;
            // cells 按房心四舍五入。鼓中搬到半格，格线与实际板缝会相差近 12 米。
            // 先验脚下实房，再沿超出的一边找邻房。交叉鼓换轴和整圈交接也按此刻房心判定。
            if (room!=null)
            {
                var delta=at-room.Position;
                int x=Across(delta.x), z=Across(delta.z);
                if ((x|z)==0) return room;
                cell.x+=x;
                cell.z+=z;
                if (cells.TryGetValue(cell,out room) && Over(room,at)) return room;
            }
            foreach (var moving in frozen)
                if ((int)moving.Deck==deck && Over(moving,at)) return moving;
            return null;
        }

        private static int Across(float d)
        {
            return d < -MyriadGrid.Pitch*.5f ? -1 : d >= MyriadGrid.Pitch*.5f ? 1 : 0;
        }

        private static bool Over(MyriadHouse room, Vector3 at)
        {
            var d=at-room.Position;
            return Across(d.x)==0 && Across(d.z)==0;
        }

        private bool Attached(Transform target)
        {
            for (var p=target; p; p=p.parent)
                if (roots.Contains(p)) return true;
            return false;
        }

        internal void AnchorTomb(Transform target,MyriadHouse home)
        {
            if(!target || home==null || disposed)return;
            Guest guest;
            if(tracked.TryGetValue(target,out guest))Assign(guest,home);
            else Add(new Guest { Target=target, Body=target.GetComponent<Rigidbody>(), FindBody=true },home);
        }

        // 挪排时棋盘还在旧格，沿用搬运登记的屋号。收桥坠落中暂时无屋，落地由 Descend 重新登记。
        internal MyriadHouse TombHome(Transform target)
        {
            return Footing(target,out _);
        }

        internal MyriadHouse Footing(Transform target,out bool falling)
        {
            falling=false;
            if(disposed || !target || !tracked.TryGetValue(target,out var guest) || guest.Gone)return null;
            falling=guest.Drop!=null;
            return falling?null:guest.House;
        }

        internal void Register(Transform target)
        {
            if (!target || disposed || tracked.ContainsKey(target) || Attached(target) ||
                ridingPet && target==ridingPet.transform || ridingChai && target==ridingChai.transform) return;
            var room=HouseAt(target.position);
            if (room==null) return;
            Add(new Guest { Target=target, Body=target.GetComponent<Rigidbody>(), FindBody=true },room);
        }

        private CharacterMainControl carried, ridingPet, ridingChai;
        internal void RideChai(CharacterMainControl actor)
        {
            ridingChai=actor;
            DetachPassenger(actor);
        }

        internal void Carry(CharacterMainControl actor)
        {
            carried=actor;
            DetachPassenger(actor);
        }

        // 遗种巢同伴与原版宠物可同时跟随。两套控制器分别解除随屋搬运。
        internal void RidePet(CharacterMainControl actor)
        {
            ridingPet=actor;
            DetachPassenger(actor);
        }

        private void DetachPassenger(CharacterMainControl actor)
        {
            Guest guest;
            if (!actor || !tracked.TryGetValue(actor.transform,out guest)) return;
            if (guest.Pinned) Pin(guest,false);
            Cancel(guest);
            Remove(guest);
        }

        internal void Register(CharacterMainControl actor)
        {
            if (!actor || disposed || actor==carried || actor==ridingPet || actor==ridingChai || actor==CharacterMainControl.Main || actor.IsMainCharacter ||
                Attached(actor.transform)) return;
            var room=HouseAt(actor.transform.position);
            if (room==null) return;
            // OnEnable 可能先于角色装配，装配结束后补全 AI、路径组件与归属层。
            Guest g;
            bool existing=tracked.TryGetValue(actor.transform,out g);
            if (!existing) g=new Guest { Target=actor.transform };
            g.Actor=actor;
            if (!g.Mover) g.Mover=actor.GetComponent<ECM2.CharacterMovement>();
            if (!g.AI) g.AI=actor.aiCharacterController ? actor.aiCharacterController : actor.GetComponentInChildren<AICharacterController>(true);
            if (g.AI && !agents.Contains(g)) { agents.Add(g); Observe(g); }
            // 遗种巢先装配战斗子树，收枪时才在根节点挂跟随寻路。两个控制器都有独立
            // Seeker；切换后必须把本层起终点与拐角修正装到实际发起下一次请求的那个。
            var route=g.Route;
            var follow=actor.GetComponent<DuckNpcMovement>();
            if(follow)
            {
                if(follow.isActiveAndEnabled)route=actor.GetComponent<AI_PathControl>();
                else if(g.AI)route=g.AI.GetComponentInChildren<AI_PathControl>(true);
            }
            if(!route)route=actor.GetComponentInChildren<AI_PathControl>(true);
            if(route && route!=g.Route)
            {
                if(g.Route)g.Route.nextWaypointDistance=g.PreviousTurn;
                g.Route=route;
                // 缩短拐点提前量，避免在窄门和桌角尚未抵达转弯点就斜切到下一段。
                g.PreviousTurn=g.Route.nextWaypointDistance;
                if (g.PreviousTurn>.44f) g.Route.nextWaypointDistance=.44f;
            }
            var seeker=g.Route && g.Route.seeker ? g.Route.seeker : actor.GetComponentInChildren<Seeker>(true);
            if (seeker && g.Seeker!=seeker)
            {
                g.Disconnect();
                g.Seeker=seeker;
                g.Reposition=path=>StartPath(g,path);
                seeker.preProcessPath+=g.Reposition;
                seeker.RegisterModifier(g);
            }
            if (!existing) Add(g,room);
            else if (!g.Pinned && !g.Relocating && g.Drop==null) Assign(g,room);
        }

        private void Add(Guest g,MyriadHouse room)
        {
            guests.Add(g);
            tracked.Add(g.Target,g);
            Assign(g,room);
        }

        private void Assign(Guest g,MyriadHouse room)
        {
            var old=g.House;
            if (old==room) return;
            if (old!=null) byRoom[old].Remove(g);
            g.House=room;
            if (room==null) return;
            byRoom[room].Add(g);
            if (g.Actor && (old==null || old.Deck!=room.Deck)) navigation.Bind(room.Deck,g.Actor);
            if (frozen.Contains(room)) Pin(g,true);
        }

        private void Pickup(InteractablePickup pickup, CharacterMainControl who)
        {
            Guest g;
            if (pickup && tracked.TryGetValue(pickup.transform,out g)) Remove(g);
        }

        private void Remove(Guest g)
        {
            if (g.Gone) return;
            g.Gone=true;
            g.Disconnect();
            Restore(g);
            RestoreMotion(g);
            if (g.Pause!=null) g.Pause.Cleanup();
            if (g.Route) g.Route.nextWaypointDistance=g.PreviousTurn;
            if (g.House!=null) byRoom[g.House].Remove(g);
            tracked.Remove(g.Target);
            agents.Remove(g);
            guests.Remove(g);
        }

        internal void Tick(Vector3 player)
        {
            if (disposed) return;
            this.player=player;
            int floor=Deck(player);
            if (floor>=0 && floor!=lastDeck)
            {
                if (lastDeck>=0) ChangedFloor();
                lastDeck=floor;
            }
            ticking.Clear();
            ticking.AddRange(guests);
            for (int i=ticking.Count-1; i>=0; --i)
            {
                Guest g=ticking[i];
                if (g.Gone) continue;
                if (!g.Target || (g.Actor && (g.Actor==CharacterMainControl.Main || g.Actor.Health && g.Actor.Health.IsDead)))
                {
                    Remove(g);
                    continue;
                }
                if (g.Drop!=null) { Descend(g); continue; }
                if (g.AI) Observe(g);
                // 抛掷时官方会在拾取物初始化后才加刚体。手雷粘在屋上后只跟随父节点。
                if (g.FindBody)
                {
                    if (!g.Body) g.Body=g.Target.GetComponent<Rigidbody>();
                    g.FindBody=false;
                }
                if (g.Pinned) continue;
                if (g.Target.parent && Attached(g.Target)) { Remove(g); continue; }
                if (!g.Actor && !g.Body && g.House!=null) continue;
                if (g.Actor && !g.Actor.gameObject.activeInHierarchy) continue;
                if (g.House!=null && g.House.Front=="roof10" && !g.Visitor && WestFall(g)) continue;
                // 非收桥期间意外失足应留在原屋。避免空洞边缘或切层的一帧延迟把演员送出整张图。
                if (g.House!=null && g.Target.position.y<g.House.Position.y-.6f && (g.Actor || g.Body))
                {
                    var at=SafeNode(g.House,g.Target.position,true);
                    if (g.Actor)
                    {
                        Cancel(g);
                        g.Actor.SetPosition(at+Vector3.up*.045f);
                    }
                    else
                    {
                        if (!g.Body.isKinematic) g.Body.velocity=Vector3.zero;
                        g.Body.position=g.Target.position=at+Vector3.up*.4f;
                    }
                    ModBehaviour.DevLog("[Myriad] recovered "+g.Target.name+" at "+at);
                    continue;
                }
                var next=HouseAt(g.Target.position);
                if (g.Actor && next==null && g.House!=null)
                {
                    Cancel(g);
                    g.Actor.SetPosition(SafeNode(g.House,g.Target.position,true)+Vector3.up*.045f);
                    continue;
                }
                if(g.Actor && next!=null)KeepBridgeFeet(g,next);
                Assign(g,next);
            }
        }

        private interface IBackupAccess
        {
            IList Read(PlayerPositionBackupManager manager);
            void Forget(IList entries,Vector3 center);
        }

        private sealed class BackupAccess<T> : IBackupAccess where T : struct
        {
            private readonly AccessTools.FieldRef<PlayerPositionBackupManager,List<T>> read;
            private readonly AccessTools.StructFieldRef<T,Vector3> point;

            public BackupAccess(FieldInfo backups,FieldInfo position)
            {
                read=AccessTools.FieldRefAccess<PlayerPositionBackupManager,List<T>>(backups);
                point=AccessTools.StructFieldRefAccess<T,Vector3>(position);
                if (read==null || point==null) throw new InvalidOperationException("Myriad backup delegates unavailable");
            }

            public IList Read(PlayerPositionBackupManager manager) { return read(manager); }

            public void Forget(IList entries,Vector3 center)
            {
                var list=(List<T>)entries;
                for (int i=list.Count-1; i>=0; --i)
                {
                    T value=list[i];
                    if (InsideBackup(point(ref value)-center)) list.RemoveAt(i);
                }
            }
        }

        private static bool InsideBackup(Vector3 delta)
        {
            return Mathf.Abs(delta.y)<6 && Mathf.Abs(delta.x)<=12 && Mathf.Abs(delta.z)<=12;
        }

        private void UseHistoryFallback(Exception error)
        {
            historyAccess=null;
            Debug.LogWarning("[Myriad] Recovery history reflection fallback: "+error);
        }

        private IList History()
        {
            if (!recovery)
            {
                var level=LevelManager.Instance;
                if (level) recovery=level.GetComponentInChildren<PlayerPositionBackupManager>(true);
            }
            if (!recovery) return null;
            if (historyAccess!=null)
            {
                try { return historyAccess.Read(recovery); }
                catch (Exception error) { UseHistoryFallback(error); }
            }
            return backups.GetValue(recovery) as IList;
        }

        internal void ChangedFloor()
        {
            if (!disposed) History()?.Clear();
        }

        private void Forget(Vector3 center)
        {
            var history=History();
            if (history==null || history.Count==0) return;
            if (historyAccess!=null)
            {
                try { historyAccess.Forget(history,center); return; }
                catch (Exception error) { UseHistoryFallback(error); }
            }
            ForgetFallback(history,center);
        }

        private void ForgetFallback(IList history,Vector3 center)
        {
            for (int i=history.Count-1; i>=0; --i)
                if (InsideBackup((Vector3)position.GetValue(history[i])-center)) history.RemoveAt(i);
        }

        private bool Offscreen(Vector3 at,Vector3 size)
        {
            if (cameraFrame!=Time.frameCount)
            {
                var game=GameCamera.Instance;
                if (!game || !game.renderCamera) return false;
                GeometryUtility.CalculateFrustumPlanes(game.renderCamera,planes);
                cameraFrame=Time.frameCount;
            }
            return !GeometryUtility.TestPlanesAABB(planes,new Bounds(at,size));
        }

        private static bool Chasing(Guest g)
        {
            var main=CharacterMainControl.Main;
            if (!main || !g.AI) return false;
            var target=g.AI.searchedEnemy;
            if (target && target.health==main.Health) return true;
            return g.AI.aimTarget && g.AI.aimTarget.IsChildOf(main.transform);
        }

        private bool ClearOfPlayer(Vector3 center)
        {
            // 主楼的换边队列在玩家进衣柜之后，按柜门朝向预接远端的围屋。
            if(player.y>210f && player.y-center.y>64f)return true;
            float x=Mathf.Max(0, Mathf.Abs(center.x-player.x)-12);
            float z=Mathf.Max(0, Mathf.Abs(center.z-player.z)-12);
            return x*x+z*z>=2500f;
        }

        internal bool CanMove(MyriadHouse room, Vector3 destination)
        {
            if (disposed || room==null || frozen.Contains(room)) return false;
            Vector3 from=room.Position, delta=destination-from;
            bool tower=room.Deck==MyriadDeck.Tower;
            // 鼓楼只有四排，半圈 48 米。各层分开判断，不能把小圈的例外放宽到三层主盘。
            if (!tower && (!ClearOfPlayer(from) || !ClearOfPlayer(destination))) return false;
            if (tower)
            {
                var center=Vector3.up*3.5f;
                var size=new Vector3(24,7,24);
                if (!Offscreen(from+center,size) || !Offscreen(destination+center,size)) return false;
            }
            foreach (var g in byRoom[room])
            {
                if (!g.Target || !g.Actor) continue;
                Vector3 at=g.Target.position;
                if (tower)
                {
                    var body=Vector3.one*2.4f;
                    if (Chasing(g) || !Offscreen(at+Vector3.up,body) || !Offscreen(at+delta+Vector3.up,body)) return false;
                }
                else if ((at-player).sqrMagnitude<2500f || (at+delta-player).sqrMagnitude<2500f) return false;
            }
            return true;
        }

        // 当前画面里的原位不能动，上帧曾入画的空位也不能临时塞屋。
        // 只在两帧取景之间交接，且要逐个检查追兵与伸出屋沿的角色。
        internal bool CanTurnTower(MyriadHouse room,Vector3 to,Vector3 feet,Plane[] previous,Plane[] current)
        {
            if(disposed || room==null || room.Deck!=MyriadDeck.Tower || frozen.Contains(room))return false;
            var from=room.Position;
            var size=new Vector3(24,7,24);
            var target=new Bounds(to+Vector3.up*3.5f,size);
            if(!GeometryUtility.TestPlanesAABB(current,target) || GeometryUtility.TestPlanesAABB(previous,target) ||
                GeometryUtility.TestPlanesAABB(current,new Bounds(from+Vector3.up*3.5f,size)))return false;
            return TowerTurnClear(room,to,feet,previous,current);
        }

        // 滑轨没有普通换边队列。两端离屏时可预接，反打时再补上刚进入镜头的一端。
        // 同时保护上帧屋址和本帧插值点，避免横竖转弯或减晕切排时带走视野里的旧屋。
        internal bool CanSlideTower(MyriadHouse room,Vector3 before,Vector3 to,Vector3 feet,Plane[] previous,Plane[] current)
        {
            if(disposed || room==null || room.Deck!=MyriadDeck.Tower || !frozen.Contains(room))return false;
            var size=new Vector3(24,7,24);
            var mid=Vector3.up*3.5f;
            if(GeometryUtility.TestPlanesAABB(previous,new Bounds(to+mid,size)) ||
                GeometryUtility.TestPlanesAABB(current,new Bounds(before+mid,size)) ||
                GeometryUtility.TestPlanesAABB(current,new Bounds(room.Position+mid,size)))return false;
            return TowerTurnClear(room,to,feet,previous,current);
        }

        private bool TowerTurnClear(MyriadHouse room,Vector3 to,Vector3 feet,Plane[] previous,Plane[] current)
        {
            var from=room.Position;
            if(MyriadGrid.Gap(from.x,from.z,feet.x,feet.z)<6 || MyriadGrid.Gap(to.x,to.z,feet.x,feet.z)<6)return false;
            var delta=to-from;
            foreach(var g in byRoom[room])
            {
                if(!g.Target || !g.Actor)continue;
                var at=g.Target.position;
                var body=Vector3.one*2.4f;
                if(Chasing(g) || (at-feet).sqrMagnitude<36 || (at+delta-feet).sqrMagnitude<36 ||
                    GeometryUtility.TestPlanesAABB(current,new Bounds(at+Vector3.up,body)) ||
                    GeometryUtility.TestPlanesAABB(previous,new Bounds(at+delta+Vector3.up,body)))return false;
            }
            return true;
        }

        private static void Cancel(Guest g)
        {
            if (g.Route)
            {
                MyriadNavigation.Cancel(g.Route.seeker);
                if (g.Route.controller) g.Route.StopMove();
            }
            else if (g.AI) g.AI.StopMove();
        }

        private void Translate(Guest g, Vector3 delta)
        {
            if (!g.Target) return;
            if (g.Actor)
            {
                if (!g.Pinned) Cancel(g);
                g.Relocating=true;
                try
                {
                    // 同屋平移保持脚下约束。ECM2.SetPosition 会先停用再启用整棵角色树，
                    // 触发 AI 重注册、武器重挂及额外物理同步；成对写入则只同步坐标与刚体。
                    if (g.Mover && g.Mover.rigidbody)
                        g.Mover.SetPositionAndRotation(g.Target.position+delta,g.Target.rotation,false);
                    else g.Actor.SetPosition(g.Target.position+delta);
                }
                finally { g.Relocating=false; }
            }
            else
            {
                if (g.Target.parent && Attached(g.Target)) return;
                var to=g.Target.position+delta;
                if (g.Body) g.Body.position=to;
                g.Target.position=to;
            }
        }

        internal void Move(MyriadHouse room, Vector3 from, Vector3 to)
        {
            if (disposed) return;
            int deck=(int)room.Deck;
            Vector3 delta=to-from;
            if (delta.sqrMagnitude<.00000001f) return;
            if (agents.Count!=0) ShiftTargets(room,from);
            var previous=Cell(deck,from);
            MyriadHouse old;
            if (cells.TryGetValue(previous,out old) && old==room) cells.Remove(previous);
            cells[Cell(deck,to)]=room;
            foreach (var g in Snapshot(room))
            {
                if (g.Gone || g.House!=room || !g.Target) continue;
                // 固定的是随屋移动的脚点，避免连续平移叠加碰撞推挤或重力的误差。
                Translate(g,g.Pinned && g.Actor ? to+g.PinnedFoot-g.Target.position : delta);
            }
            if (!frozen.Contains(room)) Forget(from);
        }

        private static void RestoreMotion(Guest g)
        {
            if (!g.ResumeMotion) return;
            g.ResumeMotion=false;
            if (g.Actor && g.Actor.movementControl) g.Actor.movementControl.MovementEnabled=true;
        }

        private void Pin(Guest g,bool value)
        {
            if (g.Pinned==value || !g.Target) return;
            g.Pinned=value;
            if (value)
            {
                if (g.Actor)
                {
                    Cancel(g);
                    // 暂停行为树不会停下角色控制器的重力和胶囊解穿。由本次锁定接管的开关才恢复。
                    g.ResumeMotion=g.Actor.movementControl && g.Actor.movementControl.MovementEnabled;
                    if (g.ResumeMotion) g.Actor.movementControl.MovementEnabled=false;
                    if (g.AI && g.AI.isActiveAndEnabled)
                    {
                        // 复用计数暂停。内含 GraphOwner.PauseBehaviour，叠加眩晕时不会提前唤醒。
                        g.Pause=new BossAIController(g.Actor,"Myriad");
                        g.Pause.Pause();
                    }
                }
                // 判定用脚下的半桥，先让出即将落下的门。门内侧轴线已预留通道。
                Vector3 local=g.Target.position-g.House.Position;
                bool east=Mathf.Abs(local.x)>Mathf.Abs(local.z);
                float along=east?local.x:local.z;
                int side=east?(along>0?2:8):(along>0?1:4);
                if (Mathf.Abs(along)>9f && Mathf.Abs(along)<10 && (g.House.Doors&side)!=0 &&
                    Mathf.Abs(east?local.z:local.x)<g.House.WidthAt(side)+.3f &&
                    !(g.House.Front=="roof10" && side==8))
                    Retreat(g,g.House,east,along);
                if (g.Actor) g.PinnedFoot=g.Target.position-g.House.Position;
            }
            else
            {
                // 收桥时角色直至落在下一层之后才解除锁定，此时尚未挂回新屋。
                if (g.Actor && g.House!=null)
                {
                    var adjust=g.House.Position+g.PinnedFoot-g.Target.position;
                    if (adjust.sqrMagnitude>.000001f) Translate(g,adjust);
                }
                RestoreMotion(g);
                if (g.Pause!=null)
                {
                    g.Pause.Resume();
                    g.Pause.Cleanup();
                    g.Pause=null;
                }
            }
        }

        // 行动开关只有一个。搬屋锁着人时岗位也要定身，就把恢复的责任接过去，不然落锁会先放开他，
        // 岗位松手时又按「本来就不能动」还原，人便再也走不了。
        internal bool TakeMotion(CharacterMainControl actor)
        {
            if (!actor || !tracked.TryGetValue(actor.transform,out var g) || !g.ResumeMotion) return false;
            g.ResumeMotion=false;
            return true;
        }

        internal bool LeaveMotion(CharacterMainControl actor)
        {
            if (!actor || !tracked.TryGetValue(actor.transform,out var g) || !g.Pinned) return false;
            g.ResumeMotion=true;
            return true;
        }

        // 移屋中的控制器不能冲刺。横闪沿实楼板试两侧，仍在同屋，更新本次锁定的局部脚点。
        // 两侧都被堵时不强移，仍由当前弹丸判定这一次闪避。
        internal bool DodgeWhilePinned(CharacterMainControl actor,ref Vector3 direction)
        {
            if (!tracked.TryGetValue(actor.transform,out var g) || !g.Pinned) return false;
            var room=g.House;
            var along=new Vector3(direction.x,0,direction.z).normalized;
            direction=Vector3.zero;
            if (room==null || !frozen.Contains(room) || g.Drop!=null || g.Gone || !g.Target) return true;
            var at=g.Target.position;
            if (!Physics.Raycast(at+Vector3.up*.31f,Vector3.down,out var start,.53f,1<<7,QueryTriggerInteraction.Ignore) ||
                start.rigidbody!=room.Body) return true;
            var chest=at+Vector3.up*1.33f;
            var ankle=at+Vector3.up*.34f;
            for (int step=4;step>=1;--step)
                for (int side=1;side>=-1;side-=2)
                {
                    float distance=step*.59f;
                    var heading=along*side;
                    var to=at+heading*distance;
                    var local=to-room.Position;
                    if (Mathf.Max(Mathf.Abs(local.x),Mathf.Abs(local.z))>8.5f || !room.FloorBetween(at,to)) continue;
                    if (Physics.CapsuleCast(ankle,chest,.31f,heading,distance,room.ObstacleLayers,QueryTriggerInteraction.Ignore) ||
                        !Physics.Raycast(to+Vector3.up*.31f,Vector3.down,out var hit,.53f,1<<7,QueryTriggerInteraction.Ignore) ||
                        hit.rigidbody!=room.Body) continue;
                    to.y+=hit.point.y-start.point.y;
                    Translate(g,to-at);
                    g.PinnedFoot=g.Target.position-room.Position;
                    direction=heading;
                    return true;
                }
            return true;
        }

        // 会随桥落下、也要让开新墙的东西。官方拾取物落地三秒后就拆掉刚体，不能只认刚体。
        private static bool Loose(Guest g)
        {
            return g.Actor || g.Body || g.Target.GetComponent<InteractableLootbox>() || g.Target.GetComponent<InteractablePickup>();
        }

        internal bool Occupied(MyriadHouse room)
        {
            if (disposed || room==null) return false;
            foreach (var g in byRoom[room])
                if (g.Target && g.Actor && g.Actor.Health && !g.Actor.Health.IsDead) return true;
            return false;
        }

        // 翻面后只移出被新家具覆盖的位置。未被遮挡的掉落、角色仍保留原来的脚点。
        internal void ProtectTurns(MyriadHouse room)
        {
            if (disposed || room==null) return;
            foreach (var g in Snapshot(room))
            {
                if (g.Gone || g.House!=room || !g.Target || !Loose(g)) continue;
                Vector3 at=g.Target.position;
                float y=room.Position.y;
                Vector3 floor=new Vector3(at.x,y,at.z);
                float top=g.Actor?1.38f:.46f;
                if (!Physics.CheckCapsule(floor+Vector3.up*.33f,floor+Vector3.up*top,.31f,
                    1<<6,QueryTriggerInteraction.Ignore)) continue;
                var to=SafeNode(room,at,true);
                to.y=at.y;
                Translate(g,to-at);
                if (g.Pinned && g.Actor) g.PinnedFoot=to-room.Position;
            }
        }

        private static Vector3 SafeNode(MyriadHouse room,Vector3 at,bool interior)
        {
            float best=float.PositiveInfinity;
            Vector3 point=room.Position;
            var heights=room.Surface;
            var walk=room.Walk;
            for (int i=0; i<walk.Length; ++i)
            {
                var p=walk[i];
                if (interior && Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.y))>8.5f) continue;
                var q=room.Position+new Vector3(p.x,heights==null?0:heights[i],p.y);
                float distance=(q-at).sqrMagnitude;
                if (distance<best) { point=q; best=distance; }
            }
            return point;
        }

        // 西翼外沿是真缺口。正常走上来的角色与抛下的物件只有在越过楼板、脚下失去支撑后才交接。
        private bool WestFall(Guest g)
        {
            var point=g.Target.position;
            var local=point-g.House.Position;
            if (local.y>=-.1f || local.x>=-8.8f || local.x< -11.8f || Mathf.Abs(local.z)>.8f ||
                !g.Actor && (!g.Body || g.Body.isKinematic) || Physics.Raycast(point+Vector3.up*.12f,
                    Vector3.down,.27f,1<<7,QueryTriggerInteraction.Ignore)) return false;
            var lower=HouseAt(new Vector3(point.x,origin[(int)MyriadDeck.Gallery].y,point.z));
            if (lower==null || frozen.Contains(lower) || !MyriadWorld.WestLanding(lower,point,out var goal)) return false;
            StartDrop(g,lower,point,goal,false,.2f);
            return true;
        }

        private void StartDrop(Guest g,MyriadHouse landing,Vector3 point,Vector3 goal,bool loop,float height)
        {
            if (g.Actor && dropFirst) goal=PairLanding(g,landing,point,goal);
            if (g.Actor && !g.Pinned) Pin(g,true);
            var drop=new Fall { Landing=landing,From=point,Started=Time.time,Loop=loop,
                Local=goal-landing.Position+Vector3.up*(g.Actor ? .055f : Mathf.Clamp(height,.14f,.6f)) };
            // 收桥、离沿和移排共用同一把角色锁，落地后按原状态恢复。
            if (!g.Actor && g.Body && !g.Body.isKinematic)
            {
                drop.Dynamic=true;
                drop.Velocity=g.Body.velocity;
                drop.Spin=g.Body.angularVelocity;
                g.Body.isKinematic=true;
            }
            g.Drop=drop;
            Assign(g,null);
        }

        private void Retreat(Guest g,MyriadHouse room,bool across,float along)
        {
            var delta=(across?Vector3.right:Vector3.forward)*(Mathf.Sign(along)*8.5f-along);
            var at=g.Target.position+delta;
            if (!room.FloorBetween(at,at) || Physics.CheckCapsule(at+Vector3.up*.35f,at+Vector3.up*1.35f,
                .33f,room.ObstacleLayers,QueryTriggerInteraction.Ignore))
            {
                var d=at-room.Position;
                if (across)delta.z-=d.z;else delta.x-=d.x;
            }
            Translate(g,delta);
        }

        // 桥分两半，两端按原来的脚点分别交接。调用时门还没落下，移动侧可能已经 Freeze。
        internal void ReleaseBridge(MyriadHouse room,int closingMask)
        {
            if (disposed || room==null || closingMask==0 || room.Deck==MyriadDeck.Tower) return;
            var group=Snapshot(room);
            for (int i=group.Count-1;i>=0;--i)
            {
                var g=group[i];
                if (g.Gone || g.House!=room || !g.Target || g.Drop!=null || !Loose(g)) continue;
                var point=g.Target.position;
                var local=point-room.Position;
                bool across=Mathf.Abs(local.x)>Mathf.Abs(local.z);
                float along=across ? local.x : local.z;
                int side=across ? (along>0?2:8) : (along>0?1:4);
                if ((closingMask&side)==0 || Mathf.Abs(along)<9.05f ||
                    Mathf.Abs(across?local.z:local.x)>room.WidthAt(side)+.3f || local.y>2.2f) continue;
                if (Mathf.Abs(along)<10)
                {
                    Retreat(g,room,across,along);
                    if (g.Pinned && g.Actor) g.PinnedFoot=g.Target.position-room.Position;
                    continue;
                }
                bool loop=room.Deck==MyriadDeck.Well;
                var deck=loop?MyriadDeck.Eaves:(MyriadDeck)((int)room.Deck+1);
                MyriadHouse landing=null;
                Vector3 goal=default(Vector3);
                float best=float.PositiveInfinity;
                foreach (var pair in byRoom)
                {
                    var lower=pair.Key;
                    if (lower.Deck!=deck) continue;
                    Vector3 hit=SafeNode(lower,point,true);
                    var off=hit-point;
                    float distance=off.x*off.x+off.z*off.z;
                    if (distance>=best) continue;
                    best=distance;
                    goal=hit;
                    landing=lower;
                }
                if (landing==null) throw new InvalidOperationException("Missing Myriad landing");
                if (best>36) ModBehaviour.DevLog("[Myriad] bridge divert "+Mathf.Sqrt(best)+"m from "+point+" to "+goal);
                StartDrop(g,landing,point,goal,loop,local.y);
                if (g.Actor) Fallen?.Invoke(g.Actor);
            }
        }

        private void Restore(Guest g)
        {
            var f=g.Drop;
            if (f==null) return;
            if (f.Dynamic && g.Body)
            {
                g.Body.isKinematic=false;
                g.Body.velocity=new Vector3(f.Velocity.x,0,f.Velocity.z);
                g.Body.angularVelocity=f.Spin;
            }
            g.Drop=null;
        }

        private void Descend(Guest g)
        {
            var f=g.Drop;
            float t=Mathf.Clamp01((Time.time-f.Started)/1.14f);
            var goal=f.Landing.Position+f.Local;
            // 正常坠落时随重力加速。井底落入下方雾带后才换到檐上，余程从上方接着落。
            var point=Vector3.Lerp(f.From,goal,t*t);
            if (f.Loop)
                point=t<.6f ? f.From-Vector3.up*(24*t*t) : goal+Vector3.up*(12*(1-t*t));
            // 桥上已锁住角色，空中只同步刚体与脚点。落地时再由原版重建一次地面接触。
            if (g.Actor)
            {
                if (t<1) Translate(g,point-g.Target.position);
                else g.Actor.SetPosition(point);
            }
            else
            {
                if (g.Body) g.Body.position=point;
                g.Target.position=point;
            }
            if (t<1) return;
            Restore(g);
            if (g.Pinned) Pin(g,false);
            Assign(g,f.Landing);
            if (g.AI)
            {
                g.AI.patrolPosition=point;
                sound(g.AI)=point;
            }
            if (g.Actor) Roster?.ChangeFloor(g.Actor,f.Landing);
        }

        internal void Freeze(MyriadHouse room, bool value)
        {
            if (disposed || room==null) return;
            if (value ? !frozen.Add(room) : !frozen.Remove(room)) return;
            if (value) Forget(room.Position);
            foreach (var g in Snapshot(room)) if (!g.Gone && g.House==room) Pin(g,value);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed=true;
            if (Current==this) Current=null;
            InteractablePickup.OnPickupSuccess-=Pickup;
            Roster=null;
            PairDrops(null,null);
            ticking.Clear();
            ticking.AddRange(guests);
            foreach (var g in ticking)
            {
                g.Disconnect();
                Restore(g);
                RestoreMotion(g);
                if (g.Pause!=null) g.Pause.Cleanup();
                if (g.Route) g.Route.nextWaypointDistance=g.PreviousTurn;
            }
            guests.Clear();
            agents.Clear();
            batch.Clear();
            ticking.Clear();
            tracked.Clear();
            byRoom.Clear();
            cells.Clear();
            historyAccess=null;
            recovery=null;
            frozen.Clear();
            roots.Clear();
        }
    }

    // COMPAT：官方 NodeCanvas 可能在 LevelManager 仍等万间铺图时就给跟班派发巡逻。
    // 若让它先分配 Path，无图分支直接返回，Seeker 下一次取消就会误回收同一条路径。
    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(AI_PathControl),nameof(AI_PathControl.MoveToPos),new Type[] {typeof(Vector3)})]
    internal static class MyriadPathStartup
    {
        [HarmonyPrefix,HarmonyPriority(Priority.First)]
        private static bool Prefix()
        {
            var owner=AstarPath.active;
            // RemoveGraph 清空各层时保留数组槽，最后一张图撤走后不能再把空槽当成有效起点。
            if (owner && owner.graphs!=null && owner.graphs.Length>0)
            {
                foreach (var graph in owner.graphs)
                    if (graph!=null) return true;
            }
            return !MyriadRaidScene.IsActiveScene;
        }
    }

    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(AICharacterController),"OnEnable",new Type[] {})]
    internal static class MyriadActorHook
    {
        [HarmonyPostfix]
        private static void Postfix(AICharacterController __instance)
        {
            var host=MyriadTenants.Current;
            if (host!=null) host.Register(__instance.CharacterMainControl ?? __instance.GetComponentInParent<CharacterMainControl>());
        }
    }

    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(ItemExtensions),nameof(ItemExtensions.Drop),new Type[] {
        typeof(ItemStatsSystem.Item),typeof(Vector3),typeof(bool),typeof(Vector3),typeof(float) })]
    internal static class MyriadDropHook
    {
        [HarmonyPostfix]
        private static void Postfix(DuckovItemAgent __result)
        {
            var host=MyriadTenants.Current;
            if (host!=null && __result) host.Register(__result.transform);
        }
    }

    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(InteractableLootbox),"Start",new Type[] {})]
    internal static class MyriadCorpseHook
    {
        [HarmonyPostfix]
        private static void Postfix(InteractableLootbox __instance)
        {
            MyriadTenants.Current?.Register(__instance.transform);
        }
    }

    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(Grenade),"Launch",new Type[] {typeof(Vector3),typeof(Vector3),typeof(CharacterMainControl),typeof(bool)})]
    internal static class MyriadGrenadeHook
    {
        [HarmonyPostfix]
        private static void Postfix(Grenade __instance)
        {
            MyriadTenants.Current?.Register(__instance.transform);
        }
    }

    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(Projectile),"UpdateMoveAndCheck",new Type[] {})]
    internal static class MyriadImpactHook
    {
        // 官方命中效果是即建即丢引用的 GameObject。只旁观这几次创建的返回值，不重写命中、伤害或回收。
        private static void Impact(GameObject effect)
        {
            var host=MyriadTenants.Current;
            if (host!=null && effect) host.Register(effect.transform);
        }

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var observe=AccessTools.Method(typeof(MyriadImpactHook),nameof(Impact));
            int seen=0;
            foreach (var code in instructions)
            {
                yield return code;
                var call=code.operand as MethodInfo;
                if (code.opcode!=OpCodes.Call || call==null || call.DeclaringType!=typeof(UnityEngine.Object) ||
                    call.Name!="Instantiate" || call.ReturnType!=typeof(GameObject)) continue;
                var args=call.GetParameters();
                if (args.Length!=3 || args[0].ParameterType!=typeof(GameObject) ||
                    args[1].ParameterType!=typeof(Vector3) || args[2].ParameterType!=typeof(Quaternion)) continue;
                yield return new CodeInstruction(OpCodes.Dup);
                yield return new CodeInstruction(OpCodes.Call,observe);
                ++seen;
            }
            if (seen!=4) Debug.LogWarning("[Myriad] Unexpected projectile impact sites: "+seen);
        }
    }
}
