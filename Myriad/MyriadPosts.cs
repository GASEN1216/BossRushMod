using System;
using System.Collections.Generic;
using ItemStatsSystem.Stats;
using NodeCanvas.Framework;
using UnityEngine;
using Post=BossRush.MyriadRoster.Post;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        // 仅暂停当前岗位实际在跑的官方树。SetPosition / 休眠再启可能重开它，下一次接管要重查。
        private sealed partial class Duty
        {
            internal readonly Post Post;
            internal readonly List<BossRushStatModifierRecord> Speed=new List<BossRushStatModifierRecord>(1);
            internal readonly GraphOwner[] Trees;
            internal AI_PathControl Tiles;
            private readonly bool[] paused;
            internal int Step,Count,East,BellLap=-1,Waiting=-1;
            internal readonly int[] Path;
            internal bool AtPass, Locked, WasMoving, Winding, Moving;
            internal float Knock,Next,Walk,Ready,Health,PinUntil,SpeedValue;
            internal MyriadWoodSteps Wood;
            internal Vector3 Target;
            internal MyriadHouse Room;
            internal Duty(Post p)
            {
                Post=p;
                Trees=p.AI.GetComponentsInChildren<GraphOwner>(true);
                paused=new bool[Trees.Length];
                if (p.Slot.Post==MyriadPost.Watchman || p.Slot.Chief==MyriadChief.NightWatch)
                    Path=new int[9*MyriadGrid.Count];
            }
            internal void Take(bool on)
            {
                for (int i=0;i<Trees.Length;i++)
                {
                    GraphOwner tree=Trees[i];
                    if (!tree || !tree.isActiveAndEnabled) continue;
                    if (on && tree.isRunning && !tree.isPaused)
                    {
                        tree.PauseBehaviour();
                        paused[i]=true;
                    }
                    if (!on && paused[i])
                    {
                        paused[i]=false;
                        if (tree.isPaused && Post.Alive && !Post.Away) tree.StartBehaviour();
                    }
                }
            }
            internal void Stop()
            {
                if (Post.AI) Post.AI.StopMove();
                if (Post.Actor) Post.Actor.SetMoveInput(Vector3.zero);
                Moving=false;
            }
            internal void Lock(bool value)
            {
                if (Locked==value || !Post.Actor || !Post.Actor.movementControl) return;
                var hold=MyriadTenants.Current;
                if (value)
                {
                    Stop();
                    WasMoving=Post.Actor.movementControl.MovementEnabled || hold?.TakeMotion(Post.Actor)==true;
                    Post.Actor.movementControl.MovementEnabled=false;
                }
                else if (!WasMoving || hold?.LeaveMotion(Post.Actor)!=true)
                    Post.Actor.movementControl.MovementEnabled=WasMoving;
                Locked=value;
            }
            internal void Go(Vector3 to,bool run,float refresh=.75f)
            {
                Lock(false);
                if (Time.time>=Walk && !Post.AI.WaitingForPathResult())
                {
                    Post.AI.MoveToPos(to);
                    Walk=Time.time+refresh;
                }
                Post.Actor.SetRunInput(run);
                Post.Actor.SetAimPoint(to+Vector3.up*.75f);
                Moving=true;
            }
            internal void Pace(float speed)
            {
                if (Mathf.Abs(SpeedValue-speed)<.01f) return;
                RuntimeStatModifierTracker.RemoveAll(Speed,"Myriad");
                SpeedValue=speed;
                if (!Post.Actor || speed<=0) return;
                float factor=speed/Mathf.Max(.1f,Post.Actor.CharacterWalkSpeed);
                RuntimeStatModifierTracker.TryAdd(Post.Actor,"WalkSpeed",factor-1,this,Speed,"Myriad",ModifierType.PercentageMultiply);
            }
        }

        private readonly List<Duty> duties=new List<Duty>(36);
        private readonly int[] patrolQueue=new int[9*48], patrolPrev=new int[9*48];
        private readonly List<BossRushStatModifierRecord> grabbed=new List<BossRushStatModifierRecord>(2);
        private Duty captor;
        private float canGrabAt;
        private int postTurn, fallenThisBeat;
        private MyriadDeck dutyDeck;
        private MyriadImpactGate impacts;
        private static MyriadPoint FlatPoint(Vector3 p) { return new MyriadPoint(p.x,p.z); }
        private static bool Cover(Vector3 a,Vector3 b)
        {
            return BossSignatureStrike.Blocked(a+Vector3.up*.8f,b+Vector3.up*.8f,false);
        }
        // 五条平行线里走得最远的那一条定长短。末端画到墙根为止。
        private static MyriadStrike Fit(MyriadStrike strike,Vector3 frame)
        {
            Vector3 from=frame+Globe(strike.Origin)+Vector3.up*.8f,dir=Globe(strike.Axis),side=Globe(strike.Axis.Left);
            float half=(strike.HalfWidth+MyriadStrike.Body)*.5f,far=0;
            for (int i=-2;i<=2;i++)
            {
                RaycastHit hit;
                if (!Physics.Raycast(from+side*(half*i),dir,out hit,strike.Reach,Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask,
                    QueryTriggerInteraction.Ignore)) return strike;
                far=Mathf.Max(far,hit.distance);
            }
            return strike.Until(far);
        }

        // 官方把视野外的人藏起来了，他身上的木屑和灰也得一起藏，不然隔着雾就漏了位置。
        private static bool InSight(CharacterMainControl who)
        {
            return who && who.characterModel && !who.characterModel.Hidden;
        }

        private static bool ActivePost(Post p)
        {
            return !p.Away && p.Alive && p.AI && p.Actor.gameObject.activeInHierarchy;
        }

        partial void PreparePositions()
        {
            Enemies.Spawned+=TakePost;
            Enemies.Died+=LostPost;
            Tenants.Fallen=FellFromBridge;
            dutyDeck=Current;
            PrepareChiefs();
        }

        private void FellFromBridge(CharacterMainControl who)
        {
            if (WholeUnmasked && !wholeDefeated)
            {
                if (whole!=null && who==whole.Actor) wholeFalling=true;
                if (partner!=null && who==partner.Actor) partnerFalling=true;
            }
            if (who && !who.IsMainCharacter && who.Health && !who.Health.IsDead &&
                Team.IsEnemy(who.Team,Teams.player) && ++fallenThisBeat==3) Stamp(4);
        }

        private void TakePost(Post p)
        {
            HushPost(p);
            var post=p.Slot.Post;
            if (post==MyriadPost.Guard && p.Seat>=0 && p.Home.Id==19) { SeatGuest(p);return; }
            if (post!=MyriadPost.Puppet && post!=MyriadPost.Mover && post!=MyriadPost.Watchman &&
                post!=MyriadPost.Pusher && post!=MyriadPost.Named && post!=MyriadPost.Drummer && post!=MyriadPost.Ranger) return;
            var d=new Duty(p);
            duties.Add(d);
            if (post==MyriadPost.Ranger)
            {
                // 檐客继续由官方行为树选位。只在寻路起步沿发瓦响，不接管移动。
                d.Tiles=p.Actor.GetComponentInChildren<AI_PathControl>(true);
                return;
            }
            if (post!=MyriadPost.Mover && post!=MyriadPost.Pusher && post!=MyriadPost.Named && post!=MyriadPost.Drummer)
            {
                d.Take(true);
                d.Stop();
            }
            StartChief(d);
        }

        private void LostPost(Post p,DamageInfo damage)
        {
            ForgetGuest(p);
            for (int i=duties.Count-1;i>=0;--i)
            {
                var d=duties[i];
                if (d.Post!=p) continue;
                Retire(d);
                duties.RemoveAt(i);
                break;
            }
            ChiefDown(p,damage);
        }
        private void Retire(Duty d)
        {
            if (captor==d) UnbindPlayer();
            d.Lock(false);
            d.Wood=default;
            d.Pace(0);
            if (d.Winding || d.Room!=null) StopCrank(d);
            d.Take(false);
            d.Post.OnPatrol=false;
        }

        // 别的楼层挪排，本层岗位也停三秒。地上的预警照样会走完，伤害却要等落锁才结算，人早以为躲过去了。
        // 所以先把起手收回，落锁后重新亮一次。滚灯停着就别画，木人的钳制同样不能跟着多拖三秒。
        private void HoldTells()
        {
            UnbindPlayer();
            foreach (var d in duels.Values)
            {
                if (!d.Tell.Pending && !d.Ready && !d.Triggered) continue;
                d.Cancel(this);
                d.Cool=Mathf.Max(d.Cool,Time.time+1f);
            }
            backs.Clear();
            if (pull) CloseDrawerFront();
            PauseLights();
            PauseWhole();
        }

        partial void OnSlide()
        {
            inkRounds.Clear();
            fallenThisBeat=0;
            if (moving==MyriadDeck.Gallery) PauseTea();
            if (moving!=Current)
            {
                if (Current==MyriadDeck.Tower) HoldShove();
                else HoldTells();
                return;
            }
            ++postTurn;
            UnbindPlayer();
            foreach (var d in duties)
            {
                d.Lock(false);
                if (d.Post.Slot.Post==MyriadPost.Puppet && d.SpeedValue>0) d.Pace(0);
                if (d.Room!=null || d.Winding) StopCrank(d);
                d.Count=d.Step=0;
                d.Waiting=-1;
                d.Walk=0;
                d.Post.OnPatrol=false;
                if (d.Moving && ActivePost(d.Post)) d.Stop();
            }
            PauseLights();
            PauseChiefs();
        }

        partial void StopPositions()
        {
            if (Tenants!=null) Tenants.Fallen=null;
            if (Enemies!=null)
            {
                Enemies.Spawned-=TakePost;
                Enemies.Died-=LostPost;
            }
            UnbindPlayer();
            foreach (var d in duties) Retire(d);
            duties.Clear();
            ClearTea();
            ClearLights();
            StopChiefs();
        }

        partial void TickPositions(Vector3 player)
        {
            if (dutyDeck!=Current)
            {
                inkRounds.Clear();
                UnbindPlayer();
                ClearLights();
                PauseChiefs();
                ++postTurn;
                foreach (var d in duties)
                {
                    Retire(d);
                    d.Count=d.Step=0;
                }
                dutyDeck=Current;
            }
            if (captor!=null && (!ActivePost(captor.Post) || Time.time>=captor.PinUntil)) UnbindPlayer();
            var me=CharacterMainControl.Main;
            if (!me || !me.Health || me.Health.IsDead) { UnbindPlayer(); return; }
            TickTea(player);
            // 每层三具木人，眼睛和玩家各看一遍就够。末用这次快照排队，不再逐人回看前队。
            int seen=0,runners=0;
            char wood=InkMark("puppet");
            foreach (var d in duties)
            {
                Post p=d.Post;
                if (p.Slot.Post!=MyriadPost.Puppet || p.Home.Deck!=Current || !ActivePost(p)) continue;
                var at=p.Actor.transform.position;
                if (Watched(me,at) || InkEye(at)) seen|=1<<p.Slot.Member;
                else if (wood=='末' && d!=captor && (at-player).sqrMagnitude<=35*35)
                {
                    var room=Find(Current,at);
                    if (room!=null && Mathf.Abs(at.y-room.Position.y)<=.9f && !Tenants.Frozen(room))
                        runners|=1<<p.Slot.Member;
                }
            }
            for (int i=duties.Count-1;i>=0;i--)
            {
                Duty d=duties[i];
                var p=d.Post;
                if (p.Home.Deck!=Current || !ActivePost(p)) continue;
                var at=p.Actor.transform.position;
                var home=Find(Current,at);
                if (home==null || Mathf.Abs(at.y-home.Position.y)>.9f || Tenants.Frozen(home)) continue;
                switch(p.Slot.Post)
                {
                    case MyriadPost.Ranger:
                        bool stepping=d.Tiles && (d.Tiles.WaitingForPathResult || d.Tiles.Moving);
                        if (stepping && !d.WasMoving && Time.time>=d.Next && (at-player).sqrMagnitude<400f)
                        {
                            sounds.Play("P12",at);
                            d.Next=Time.time+1.45f;
                        }
                        d.WasMoving=stepping;
                        break;
                    case MyriadPost.Watchman:
                        if (Current==MyriadDeck.Gallery) Patrol(d,home,at,player,2.9f);
                        else d.Take(false);
                        break;
                    case MyriadPost.Puppet:
                        Puppet(d,me,at,player,seen,runners,wood);
                        break;
                    case MyriadPost.Mover:
                        if (Current==MyriadDeck.Gallery || Current==MyriadDeck.Well) Crank(d,home,at,player);
                        break;
                    case MyriadPost.Pusher:
                        if (Current==MyriadDeck.Gallery) PushLights(d,home,player,false);
                        break;
                    default: TickChief(d,home,at,player,seen); break;
                }
                // 移排冻结主楼岗位。鼓楼有自己的节拍，不能延长入场镜头或挤掉归镜后的预警。
                if (shifting && Current!=MyriadDeck.Tower) return;
            }
            TickLights(player);
            TickChiefs(player);
        }

        // 起点和终点必须为同一屋号，且中间恰好跨过八次东门。三门/双门牌局可南北绕行，
        // 不允许向西掉头；无闭环的岗位留在原地等下一声鼓，不重发牌、不穿门。
        private bool PlanWatch(Duty d,int start)
        {
            const int n=MyriadGrid.Count;
            for (int i=0;i<patrolPrev.Length;i++) patrolPrev[i]=-1;
            patrolPrev[start]=start;
            int head=0,tail=1,end=8*n+start;
            patrolQueue[0]=start;
            while (head<tail && patrolPrev[end]<0)
            {
                int node=patrolQueue[head++], room=node%n, count=node/n;
                for (int i=0;i<3;i++)
                {
                    int side=i==0 ? MyriadGrid.East : i==1 ? MyriadGrid.North : MyriadGrid.South;
                    if (count==8 && side==MyriadGrid.East) continue;
                    int next=Gallery.LinkedRoom(room,side);
                    if (next<0 || DarkRoom(next)) continue;
                    int index=next+n*(count+(i==0 ? 1 : 0));
                    if (patrolPrev[index]>=0) continue;
                    patrolPrev[index]=node;
                    patrolQueue[tail++]=index;
                }
            }
            d.Count=d.Step=0;
            d.Waiting=postTurn;
            if (patrolPrev[end]<0) return false;
            for (int at=end;at!=start;at=patrolPrev[at]) d.Path[d.Count++]=at%n;
            Array.Reverse(d.Path,0,d.Count);
            d.Waiting=-1;
            return true;
        }

        private bool Patrol(Duty d,MyriadHouse home,Vector3 at,Vector3 player,float pace)
        {
            Post p=d.Post;
            d.Take(true);
            d.Pace(pace);
            if (d.Step==d.Count && (d.Waiting==postTurn || !PlanWatch(d,home.Id)))
            {
                p.OnPatrol=false;
                if (d.Moving) d.Stop();
                return false;
            }
            p.OnPatrol=true;
            var next=ById[(int)Current,d.Path[d.Step]];
            if (DarkRoom(next.Id))
            {
                d.Step=d.Count=0;
                d.Waiting=postTurn;
                d.Stop();
                return false;
            }
            if (Time.time>=d.Knock)
            {
                d.Knock=Time.time+1.85f;
                bool muffled=Cover(at,player);
                sounds.Play(muffled?"P02":"P01",p.Actor.transform);
                if (!muffled && p.Slot.Post==MyriadPost.Watchman) CombatLine(p,"CALL.Watchman");
            }
            var gap=at-player;
            if (gap.sqrMagnitude<6*6 && !d.AtPass && !Cover(at,player))
            {
                int lap=d.East/8;
                if (d.BellLap>=0 && lap>d.BellLap) sounds.Play("P03",p.Actor.transform);
                d.AtPass=true;
                d.BellLap=lap;
                if (p.Slot.Post==MyriadPost.Watchman)
                {
                    CheckWatchSpot(player);
                    var run=Quests;
                    if (run!=null)
                    {
                        if (!run.HasWatchSpot) watchPoint=player;
                        run.WatchmanPassed(p.Slot.Id,lap);
                    }
                }
            }
            if (gap.sqrMagnitude>9*9) d.AtPass=false;
            if (home==next)
            {
                if (d.Target.x>.5f) ++d.East;
                ++d.Step;
                d.Walk=0;
                return true;
            }
            Vector3 delta=next.Position-home.Position;
            bool seam=delta.sqrMagnitude>30*30;
            if (seam) delta=-delta;
            Vector3 axis=d.Target=delta.normalized;
            Vector3 goal=next.Position-axis*8.5f;
            if (seam)
            {
                Vector3 lip=home.Position+axis*10.5f;
                if ((at-lip).sqrMagnitude<.85f)
                {
                    if (gap.sqrMagnitude<2500 || (goal-player).sqrMagnitude<2500 || BossSignatureStrike.InView(p.Actor))
                    {
                        d.Stop();
                        return false;
                    }
                    d.Stop();
                    p.Actor.SetPosition(next.Position-axis*10.5f+Vector3.up*.04f);
                    Tenants.Register(p.Actor);
                    d.Take(true);
                    d.Walk=0;
                    return true;
                }
                goal=lip;
            }
            d.Go(goal,false,1.8f);
            return false;
        }

        private static bool Watched(CharacterMainControl me,Vector3 at)
        {
            Vector3 line=at-me.transform.position;
            line.y=0;
            return line.sqrMagnitude<36*36 && Vector3.Dot(me.CurrentAimDirection,line.normalized)>.55f &&
                !Cover(me.transform.position,at);
        }

        private void UnbindPlayer()
        {
            if (captor==null) return;
            RuntimeStatModifierTracker.RemoveAll(grabbed,"Myriad");
            // 刚松开时三具木人共用原本的两秒冷却。否则轮流接手能把玩家无限定在原地。
            canGrabAt=Time.time+MyriadStrings.Bind;
            captor=null;
        }

        private void Puppet(Duty d,CharacterMainControl me,Vector3 at,Vector3 player,int seen,int runners,char wood)
        {
            Post p=d.Post;
            d.Take(true);
            Pose(p.Actor,MyriadPose.Wood,.18f);
            bool watched=!MyriadStrings.Advances(p.Slot.Member,seen);
            if (InkPuppetWait(d,wood,watched,runners,captor==d || (at-player).sqrMagnitude>35*35))
            {
                d.Lock(true);
                d.Walk=0;
                return;
            }
            if (captor==null && Time.time>=canGrabAt && (at-player).sqrMagnitude<=1.1f*1.1f &&
                !Cover(at,player) && !BossSkillDamageRules.IsDodging(me))
            {
                d.Lock(true);
                if (!RuntimeStatModifierTracker.TryAdd(me,"WalkSpeed",-1,d,grabbed,"Myriad",ModifierType.PercentageMultiply,out _) ||
                    !RuntimeStatModifierTracker.TryAdd(me,"RunSpeed",-1,d,grabbed,"Myriad",ModifierType.PercentageMultiply,out _))
                {
                    RuntimeStatModifierTracker.RemoveAll(grabbed,"Myriad");
                    canGrabAt=Time.time+MyriadStrings.Bind;
                    return;
                }
                captor=d;
                d.PinUntil=Time.time+MyriadStrings.Bind;
                sounds.Play("P11",p.Actor.transform);
                PapermanGrab();
                return;
            }
            if (d.Locked || Time.time>=d.Knock)
            {
                d.Knock=Time.time+.68f;
                sounds.Play("P10",p.Actor.transform);
                if (InSight(p.Actor)) fx.Play(MyriadFx.Joint,p.Actor.transform,at+Vector3.up*.83f,player-at,.32f);
            }
            d.Go(player,false,.45f);
        }

        private void StopCrank(Duty d)
        {
            if (d.Winding && d.Post.Actor)
            {
                sounds.Stop("P05",d.Post.Actor.transform);
                sounds.Play("P06",d.Post.Actor.transform);
            }
            d.Room=null;
            d.Winding=false;
            d.Next=Time.time+8;
            d.Take(false);
        }

        private void Crank(Duty d,MyriadHouse home,Vector3 at,Vector3 player)
        {
            var p=d.Post;
            if (d.Room==null)
            {
                if (Time.time<d.Next || !p.AI.searchedEnemy || p.AI.searchedEnemy!=CharacterMainControl.Main.mainDamageReceiver) return;
                float best=0;
                foreach (Vector2 v in home.Walk)
                {
                    if (Mathf.Max(Mathf.Abs(v.x),Mathf.Abs(v.y))>8.5f || v.sqrMagnitude<=best) continue;
                    best=v.sqrMagnitude;
                    d.Target=new Vector3(v.x,0,v.y);
                }
                if (best==0) return;
                d.Room=home;
                d.Walk=0;
                d.Health=p.Actor.Health.CurrentHealth;
            }
            d.Take(true);
            if (home!=d.Room || p.Actor.Health.CurrentHealth<d.Health)
            {
                d.Stop();
                StopCrank(d);
                return;
            }
            Vector3 goal=home.Position+d.Target;
            if (!d.Winding)
            {
                if ((at-goal).sqrMagnitude>.85f) { d.Go(goal,true); return; }
                d.Stop();
                d.Ready=Time.time+6;
                d.Winding=true;
                CombatLine(p,"CALL.Mover");
                sounds.Play("P04",p.Actor.transform);
                sounds.Play("P05",p.Actor.transform);
            }
            Pose(p.Actor,MyriadPose.Winch,.18f);
            if (Time.time<d.Ready || !Navigation.Ready) return;
            var shift=new MyriadShift(true,CellAt(Current,player)/MyriadGrid.Cols,1);
            StopCrank(d);
            BeginSingle(shift,SlideSource.Crank);
        }

// 一盏灯每过一个屋心即以该屋为锚点重新绘制下一段。移动判定只取这一帧扫过的线段。
        private sealed class LightRun
        {
            internal Post Owner;
            internal MyriadHouse Crossing;
            internal bool Row,HitPlayer,Bridge;
            internal float Seconds,Starts;
            internal bool Cold;
            internal MyriadShutter Shutter;
            internal MyriadLanternTrail Trail;
            internal int Fx,Segment=-1,Waiting=-1;
            internal readonly float[] Hit=new float[112];
        }
        private readonly List<LightRun> lightRuns=new List<LightRun>(5);

        private bool Lane(int id,bool row)
        {
            int room=id,count=row?8:6;
            for (int i=0;i<count;i++)
            {
                room=Gallery.LinkedRoom(room,row?2:1);
                if (room<0) return false;
            }
            return room==id;
        }

        private MyriadHouse ClosestLane(MyriadHouse home,bool both)
        {
            // 只沿当前实际已接上的桥找出发口，横竖相交的两灯必须共用同一间。
            int head=0,tail=1;
            patrolQueue[0]=home.Id;
            ulong seen=1UL<<home.Id;
            while (head<tail)
            {
                int id=patrolQueue[head++];
                var here=ById[(int)Current,id];
                if (Lane(id,true) && (!both || Lane(id,false))) return here;
                for (int side=1;side<=8;side<<=1)
                {
                    int other=Gallery.LinkedRoom(id,side);
                    if (other<0 || (seen & (1UL<<other))!=0 || DarkRoom(other) ||
                        (ById[(int)Current,other].Position-here.Position).sqrMagnitude>25*25) continue;
                    seen|=1UL<<other;
                    patrolQueue[tail++]=other;
                }
            }
            return null;
        }

        private void PushLights(Duty d,MyriadHouse home,Vector3 player,bool both)
        {
            var p=d.Post;
            if (Time.time<d.Next || d.Waiting==postTurn) return;
            if (d.Room==null)
            {
                if (!p.AI.searchedEnemy && (p.Actor.transform.position-player).sqrMagnitude>18*18) return;
                foreach (var light in lightRuns) if (light.Owner==p) return;
                d.Room=ClosestLane(home,both);
                if (d.Room==null) { d.Waiting=postTurn; return; }
                d.Walk=0;
            }
            d.Take(true);
            if (home!=d.Room)
            {
                Vector2 near=Vector2.one*20;
                foreach (var v in d.Room.Walk) if (v.sqrMagnitude<near.sqrMagnitude) near=v;
                d.Go(d.Room.Position+new Vector3(near.x,0,near.y),true);
                return;
            }
            d.Stop();
            LightStart(p,home,true);
            if (both) LightStart(p,home,false);
            CombatLine(p,both?"B08.call":"CALL.Pusher");
            sounds.Play("P07",home.Position);
            d.Room=null;
            d.Next=Time.time+MyriadRollingLights.Lap*2+5;
            d.Take(false);
        }

        private void LightStart(Post p,MyriadHouse house,bool row)
        {
            var light=new LightRun { Owner=p,Crossing=house,Row=row };
            WarnLight(light);
            lightRuns.Add(light);
        }

        private void WarnLight(LightRun light)
        {
            var warning=MyriadStrike.Aim(light.Row?MyriadMove.LanternX:MyriadMove.LanternZ,
                new MyriadPoint(0,0),light.Row?new MyriadPoint(1,0):new MyriadPoint(0,1),24);
            light.Starts=Time.time+warning.Delay;
            light.Fx=fx.Warn(warning,light.Crossing.Root);
        }

        private void ClearLights()
        {
            foreach (var run in lightRuns) fx.Cancel(run.Fx);
            lightRuns.Clear();
        }

        private void PauseLights()
        {
            foreach (var light in lightRuns)
            {
                fx.Cancel(light.Fx);
                light.Segment=-1;
                light.Shutter.Lift();
                light.Waiting=-2;
            }
        }

        private void TickLights(Vector3 player)
        {
            for (int i=lightRuns.Count-1;i>=0;--i)
            {
                LightRun light=lightRuns[i];
                if (light.Waiting==postTurn) continue;
                if (light.Waiting!=-1)
                {
                    if (!Lane(light.Crossing.Id,light.Row)) { light.Waiting=postTurn;continue; }
                    light.Waiting=-1;
                    // 起手被挪排打断时，等通路接好再给完整预告。已经滚动的灯从原处续走。
                    if (light.Seconds==0) WarnLight(light);
                }
                if (Time.time<light.Starts) continue;
                const float lap=MyriadRollingLights.Lap;
                int n=light.Row?8:6;
                float segmentTime=lap/n;
                var axis=light.Row?Vector3.right:Vector3.forward;
                float from=light.Seconds,until=Mathf.Min(2*lap,from+Time.deltaTime);
                int seg=(int)(from/segmentTime);
                float progress=from/segmentTime-seg;
                var origin=light.Crossing.Position;
                int cell=Gallery.CellOf(light.Crossing.Id);
                int index=MyriadGrid.Cell(cell%8+(light.Row?seg:0),cell/8+(light.Row?0:seg));
                var here=AtCell(MyriadDeck.Gallery,index);
                var pos=here.Position+axis*(24*progress);
                if (InkLantern(light,here,pos,axis)) continue;
                if (light.Segment!=seg)
                {
                    fx.Cancel(light.Fx);
                    light.Segment=seg;
                    light.Bridge=progress>.5f;
                    light.Fx=light.Cold
                        ? fx.InkLanternBody(here.Root,pos,axis,segmentTime*(1-progress),24*(1-progress))
                        : fx.Play(MyriadFx.Lantern,here.Root,pos,axis,segmentTime*(1-progress),false,24*(1-progress));
                }
                if (progress>=.5f && !light.Bridge)
                {
                    light.Bridge=true;
                    sounds.Play("P08",pos);
                }
                HitLight(light,CharacterMainControl.Main,0,origin,from,until);
                foreach (var post in Enemies.Posts)
                    if (post.Home.Deck==Current && ActivePost(post))
                        HitLight(light,post.Actor,post.Slot.Id+1,origin,from,until);
                var who=CharacterMainControl.Main;
                if (who && light.Trail.Step(light.Row,FlatPoint(player),FlatPoint(pos),Time.deltaTime,
                    who.CharacterRunSpeed,light.HitPlayer || Traveling || InCloset)) Stamp(11);
                light.Seconds=until;
                if (until>=2*lap)
                {
                    fx.Cancel(light.Fx);
                    lightRuns.RemoveAt(i);
                }
            }
        }

        private void HitLight(LightRun run,CharacterMainControl target,int id,Vector3 origin,float from,float until)
        {
            if (run.Cold) return;
            if (run.Hit[id]>from || !target || !target.Health || target.Health.IsDead) return;
            Vector3 pos=target.transform.position;
            if (Mathf.Abs(pos.y-origin.y)>1.9f) return;
            var feet=FlatPoint(pos);
            var sweep=MyriadRollingLights.Sweep(run.Row,FlatPoint(origin),from,until,feet);
            if (!sweep.Covers(feet)) return;
            run.Hit[id]=until+1;
            Vector3 source=new Vector3(sweep.Origin.X,origin.y,sweep.Origin.Z);
            if (Cover(source,pos) || BossSkillDamageRules.IsDodging(target)) return;
            if (id==0)
            {
                if (!impacts.Accept(Time.time)) return;
                run.HitPlayer=true;
            }
            else if (Enemies.Posts[id-1].Slot.Post!=MyriadPost.Named)
                CombatLine(Enemies.Posts[id-1],"CALL.roll");
            var damage=new DamageInfo(null){damageType=DamageTypes.normal,damageValue=sweep.HeavyDamage,
                damagePoint=pos+Vector3.up*.7f,damageNormal=(pos-source).normalized};
            damage.AddElementFactor(ElementTypes.physics,1);
            if (target.mainDamageReceiver) target.mainDamageReceiver.Hurt(damage);
            else target.Health.Hurt(damage);
            sounds.Play("P09",pos);
        }

        partial void PrepareChiefs();
        partial void StartChief(Duty d);
        partial void TickChief(Duty d,MyriadHouse home,Vector3 at,Vector3 player,int seen);
        partial void TickChiefs(Vector3 player);
        partial void PauseChiefs();
        partial void StopChiefs();
        partial void ChiefDown(Post p,DamageInfo info);
    }
}
