using System;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        private sealed class Rhythm
        {
            internal float Due;
            internal bool Warned, Played;
            internal bool Miss, Single, SecondHit;
            internal float ResumeAt;
            internal MyriadGrid Preview;
            internal float PreviewAt;
            internal readonly MyriadBeat[] Beats = new MyriadBeat[3];
        }

        private readonly Rhythm galleryClock=new Rhythm(), wellClock=new Rhythm();
        private readonly Vector3[] start=new Vector3[48], arrive=new Vector3[48];
        private readonly bool[] animated=new bool[48], affects=new bool[48], held=new bool[48];
        private readonly int[] warning=new int[96];
        private bool shifting, tutorialBeat;
        // 整图刷新逐间核对四层的格心。主楼滑到一半、鼓楼推到一半都对不上，要等两边都落锁。
        private bool Settled { get { return !shifting && !TowerMoving && Navigation.Ready; } }
        // 只看脚下这一层。别的楼层挪排时本层没动，读着的纸和说着的话都不必收。
        private bool FloorMoving { get { return Current==MyriadDeck.Tower ? opCount!=0 : shifting && moving==Current; } }
        private int beatIndex, hallBeats, cueDistance;
        private bool brakePlayed;
        private float nextBeat, began;
        private MyriadDeck moving;
        private MyriadGrid after;
        private MyriadBeat[] forecast;
        private Vector2Int originAfter;
        private Transform audible;
        private MyriadGrid ActiveGrid { get { return Current==MyriadDeck.Well ? Well : Gallery; } }

        internal void StartClocks()
        {
            Navigation.Bind(Current,CharacterMainControl.Main);
            BindHaze();
            InitPresentation();
            ResetBeat(false,0);
            ResetBeat(true,0);
            if(First)galleryClock.Due=0;
        }

        // 首次教学保留两间屋的位置和第一次手动合屋的机会。
        internal void FirstDrum()
        {
            if(!First || tutorialBeat || shifting)return;
            tutorialBeat=true;
            galleryClock.Beats[0]=new MyriadBeat(0,new MyriadShift(false,1,1),new MyriadShift(false,5,-1));
            ResetBeat(false,1);
            galleryClock.Due=Time.time+MyriadRules.LampWarning(Pattern);
        }

        // 鼓楼独立循环。楼下仍以升斗为原点，避免把半座桥送到鼓楼玩家脚下的另一圈。
        private Vector3 BeatFocus(Vector3 player)
        {
            if (InCloset)
            {
                // 屋中屋远在楼顶上空。楼下按入柜处的实际出口规划，保留玩家的真实高度。
                var exit=inLoom ? LoomFocus(player) : ClosetExit(innerId);
                return new Vector3(exit.x,player.y,exit.z);
            }
            if (Current != MyriadDeck.Tower) return player;
            var hoist = ById[(int)MyriadDeck.Well, CentralHoist].Position;
            return new Vector3(hoist.x, player.y, hoist.z);
        }

        private void PlanBeats(bool well,int keep)
        {
            Rhythm rhythm=well ? wellClock : galleryClock;
            MyriadGrid next=(well ? Well : Gallery).Copy();
            MyriadGalleryExits? exits=well ? (MyriadGalleryExits?)null : GalleryExits;
            int player=next.RoomAt(CellAt(well ? MyriadDeck.Well : MyriadDeck.Gallery, BeatFocus(CharacterMainControl.Main.transform.position)));
            for(int i=0;i<rhythm.Beats.Length;i++)
            {
                if(i>=keep)
                {
                    var beat=next.Plan(Rng,player,pattern:Pattern,exits:exits);
                    if(!well && (First && !drumLesson && !leftApproach || WatchingDoor))
                    {
                        for(int retry=0;retry<48;retry++)
                        {
                            var test=next.Copy();
                            test.Apply(beat);
                            if(ClearApproach(next,test) &&
                                HeldThroughBeat(next,beat))break;
                            beat=retry==47 ? default : next.Plan(Rng,player,pattern:Pattern,exits:exits);
                        }
                    }
                    rhythm.Beats[i]=beat;
                }
                next.Apply(rhythm.Beats[i]);
            }
        }

        private void ResetBeat(bool well,int keep)
        {
            Rhythm rhythm=well ? wellClock : galleryClock;
            if(rhythm.Warned)ClearWarning(well);
            rhythm.Due=Time.time+MyriadRules.Interval(Pattern,well);
            rhythm.Warned=rhythm.Played=false;
            PlanBeats(well,keep);
        }

        private bool SoundingBeat { get { return galleryClock.Played || wellClock.Played; } }

        // 两层共用一次滑行。发出第一槌前让已上弦且会抢先落下的动作先完成，
        // 避免六秒绞盘在第三槌前换排，或两层同拍却只有一层能动。
        private bool WaitToSound(Rhythm rhythm)
        {
            if (shifting || TowerMoving || SoundingBeat || !Navigation.Ready || TokenBusy) return true;
            if (Traveling && (heldRail==null || rhythm!=RailClock || leavingRail>=0 || Time.time-boarded<.48f)) return true;
            foreach (var d in duties)
                if (d.Winding && d.Ready<=rhythm.Due && d.Post.Alive && !d.Post.Away && d.Post.Home.Deck==Current)
                    return true;
            if (Current==MyriadDeck.Well)
                foreach (var d in duels.Values)
                    if (d.Post.Slot.Chief==MyriadChief.InkLine && d.Tell.Pending && d.Post.Alive && !d.Post.Away)
                        return true;
            return false;
        }

        // 图上的起手按钮、风险确认和正式提交共用当前时钟。另一层已起槌也要等它落锁。
        private bool CanStartBeat()
        {
            if (InCloset) return false;
            if (Current == MyriadDeck.Tower) return CanCounter && Navigation.Ready;
            if (SoundingBeat || shifting || TowerMoving || Traveling || TokenBusy || striking ||
                !CanUseSite() || !Navigation.Ready) return false;
            var rhythm = Current == MyriadDeck.Well ? wellClock : galleryClock;
            return rhythm.Due <= 0 || rhythm.Due - Time.time > 5f;
        }

        private bool TryBeat(MyriadShift shift)
        {
            if (Current == MyriadDeck.Tower || shift.Steps == 0 || Math.Abs(shift.Steps) > 2 || !CanStartBeat()) return false;
            return BeginToken(()=>BeginManual(shift));
        }

        // 只由玩家的鼓令提交。绞盘走同一套物理流程，不能获得玩家委托与门牌资格。
        private bool BeginManual(MyriadShift shift)
        {
            return BeginSingle(shift,SlideSource.DrumToken);
        }

        private bool BeginSingle(MyriadShift shift,SlideSource source)
        {
            if(SoundingBeat || shifting || TowerMoving || Traveling || !Navigation.Ready || Current==MyriadDeck.Tower)return false;
            var board=ActiveGrid.Copy();
            board.Shift(shift);
            planCount=1;
            plan[0]=shift;
            BeginSlide(Current==MyriadDeck.Well ? MyriadDeck.Well : MyriadDeck.Gallery,board,
                CharacterMainControl.Main.transform.position,source);
            return true;
        }

        private void ClearWarning(bool well)
        {
            (well ? wellClock : galleryClock).Preview = null;
            nextNotice = 0;
            int first=well?48:0;
            for(int i=first;i<first+48;++i)
            {
                if(warning[i]!=0)fx.Cancel(warning[i]);
                warning[i]=0;
            }
        }

        private void TickBeat(bool well,Vector3 p)
        {
            Rhythm rhythm=well ? wellClock : galleryClock;
            if(rhythm.Due<=0)return;
            if(shifting && !natural && moving==(well?MyriadDeck.Well:MyriadDeck.Gallery))return;
            float left=rhythm.Due-Time.time;
            var deck=well ? MyriadDeck.Well : MyriadDeck.Gallery;
            var board=well ? Well : Gallery;
            var beat=rhythm.Beats[0];
            if(!rhythm.Warned && left<=MyriadRules.LampWarning(Pattern))
            {
                rhythm.Warned=true;
                // 还没排入第一槌时就作决定。保留原倒数，落在零秒后才留空两秒。
                rhythm.Miss=TryDropBeat(deck,p);
                rhythm.Single=rhythm.SecondHit=false;
                rhythm.ResumeAt=0;
                var future=board.Copy();
                future.Apply(beat);
                rhythm.Preview = future;
                rhythm.PreviewAt = Time.time + 1.45f;
                Func<float> endAt=()=>rhythm.Due+(rhythm.Miss?2f:0f);
                for(int i=0;i<48;++i)
                {
                    if(future.CellOf(i)==board.CellOf(i))continue;
                    var home=ById[(int)deck,i];
                    warning[(well?48:0)+i]=fx.Lamps(home.Lamps,Mathf.Max(left,.05f),well && i>=24,endAt);
                }
            }
            if(!rhythm.Played && left<=MyriadRules.AudioLead(Pattern))
            {
                if(WaitToSound(rhythm))
                {
                    rhythm.Due=Time.time+MyriadRules.AudioLead(Pattern);
                    return;
                }
                rhythm.Played=true;
                rhythm.Miss &= MayDropNow(deck,p);
                rhythm.Single=rhythm.Miss;
                if (rhythm.Single) sounds.Play("D09",Find(deck,p).Root);
                else sounds.Warn(Pattern,Current!=deck,Find(deck,p).Root);
            }
            if (rhythm.Single && !rhythm.SecondHit && left<=(Pattern==MyriadPattern.Rush ? .75f : 1.5f))
            {
                rhythm.SecondHit=true;
                sounds.Play("D10",Find(deck,p).Root);
            }
            if(left>0 || shifting || TowerMoving || !Navigation.Ready)return;
            if(Traveling && (heldRail==null || deck!=Current || leavingRail>=0 || Time.time-boarded<.48f))return;
            if (rhythm.Single)
            {
                if (!MayDropNow(deck,p)) rhythm.Miss=false;
                if (rhythm.Miss)
                {
                    if (rhythm.ResumeAt<=0) rhythm.ResumeAt=Time.time+2f;
                    if (Time.time<rhythm.ResumeAt) return;
                }
                sounds.Play("D11",Find(deck,p).Root);
            }
            if (Current==deck) CountNaturalBeat(rhythm.Miss);
            rhythm.Single=rhythm.Miss=false;
            rhythm.ResumeAt=0;
            ClearWarning(well);
            sounds.Impact(Pattern);
            if (Current==deck && Story.SignedBefore && Quests?.HeardBeat(true, (int)Pattern)==true)
            {
                Duckov.UI.NotificationText.Push(MyriadLines.Text("D0"+((int)Pattern+1)+".shift"));
            }
            CompanionBeat();
            int player=board.RoomAt(CellAt(deck,p));
            bool valid=beat.Count>0 && board.CanApplyNatural(beat,player,well ? (MyriadGalleryExits?)null : GalleryExits);
            if(valid)
            {
                CancelToken();
                var future=board.Copy();
                future.Apply(beat);
                planCount=beat.Count;
                for(int k=0;k<planCount;k++)plan[k]=beat[k];
                BeginSlide(deck,future,p,SlideSource.Clock);
            }
            else
            {
                // 保底校验取消了挪动，玩家仍听到了本层这一声鼓。不能沿用上一趟绞盘或墨线的来源。
                slideSource=SlideSource.Clock;
                moving=deck;
                ++beatIndex;
                // 老漏只押下一声廊间鼓。空响也要结算，上一拍挪过的排不能算作这一拍命中。
                planCount=0;
                if(deck==MyriadDeck.Gallery)ResolveBet();
            }
            rhythm.Beats[0]=rhythm.Beats[1];
            rhythm.Beats[1]=rhythm.Beats[2];
            if(valid)
            {
                rhythm.Due=Time.time+MyriadRules.Interval(Pattern,well);
                rhythm.Warned=rhythm.Played=false;
            }
            else ResetBeat(well,0);
        }

        private readonly MyriadShift[] plan=new MyriadShift[3];
        private readonly Vector3[,] deltas=new Vector3[3,48];
        private readonly bool[,] slideTrack=new bool[3,48];
        private int planCount, stages, finishedStage;
        private ulong distantTracks;
        private enum SlideSource { None, Clock, DrumToken, Crank, InkLine }
        private SlideSource slideSource;
        private bool natural { get { return slideSource==SlideSource.Clock; } }

        internal static Vector3 NearestCopy(Vector3 at,Vector3 viewer)
        {
            at.x=(float)MyriadGrid.Nearest(at.x,viewer.x,MyriadGrid.Width);
            at.z=(float)MyriadGrid.Nearest(at.z,viewer.z,MyriadGrid.Height);
            return at;
        }

        private void BeginSlide(MyriadDeck deck, MyriadGrid future, Vector3 p, SlideSource source)
        {
            paper?.FinishExposure();
            slideSource=source;
            moving=deck;
            if (!natural)
            {
                var interrupted=deck==MyriadDeck.Well?wellClock:galleryClock;
                if(interrupted.Warned)ClearWarning(deck==MyriadDeck.Well);
                interrupted.Warned=interrupted.Played=false;
            }
            after=future;
            shifting=true;
            if (moving==Current) CompanionBeat();
            PausePosts();
            paper?.ReleaseTriggers();
            stillBeat=mapData!=null && mapData.ReducedMotion;
            stillPlaced=false;
            var board=deck==MyriadDeck.Well ? Well : Gallery;
            int layer=(int)deck;
            var sim=board.Copy();
            int player=Current==deck && !InCloset && Mathf.Abs(p.y-Height(deck))<6f ?
                board.RoomAt(CellAt(deck,p)) : -1;
            // 升斗所在排也可能移动。沿用玩家站在这间屋时的坐标抵消，逻辑格仍照常变。
            int pivot=Current==MyriadDeck.Tower && deck==MyriadDeck.Well ? CentralHoist : player;
            originAfter=offset[layer];
            stages=finishedStage=0;
            Array.Clear(slideTrack,0,slideTrack.Length);
            Array.Clear(deltas,0,deltas.Length);
            Array.Clear(affects,0,48);
            // 同向平行排同拍走，横竖交叉则分段过锁，不能让两间实体斜穿。
            for(int j=0;j<planCount;j++)
            {
                MyriadShift op=plan[j];
                if(j==0 || op.Row!=plan[j-1].Row)++stages;
                Vector3 distance=(op.Row?Vector3.right:Vector3.forward)*(op.Steps*24);
                bool pin=pivot>=0 && op.Destination(sim.CellOf(pivot))!=sim.CellOf(pivot);
                if(pin)originAfter-=op.Row?new Vector2Int(op.Steps,0):new Vector2Int(0,op.Steps);
                for(int i=0;i<48;++i)
                {
                    bool move=op.Destination(sim.CellOf(i))!=sim.CellOf(i);
                    if(move)affects[i]=true;
                    if(move!=pin)deltas[stages-1,i]+=move?distance:-distance;
                }
                sim.Shift(op);
            }
            if(deck==MyriadDeck.Gallery)BeginTurns();
            audible=null;
            brakePlayed=false;
            float closest=float.PositiveInfinity;
            distantTracks=0;
            var span=VisibleRows(deck,p);
            for(int i=0;i<48;i++)
            {
                var home=ById[layer,i];
                var from=home.Position;
                start[i]=from;
                bool moves=false;
                Vector3 end=from;
                bool seen=false;
                for(int j=0;j<stages;j++)
                {
                    var delta=deltas[j,i];
                    if(delta==Vector3.zero)continue;
                    moves=true;
                    // 同一段沿整排共用速度。截断近排的一端会让先到的屋子穿进尚未离开的远屋。
                    // 用垂直于轨道的距离选排，转向前再一次性交接远排，下一段独立选列。
                    bool continuous=TrackInView(end,delta,p,span);
                    slideTrack[j,i]=continuous;
                    if(!continuous && Current!=MyriadDeck.Tower)distantTracks|=1UL<<i;
                    seen|=continuous;
                    end+=delta;
                }
                arrive[i]=moves ? NearestCopy(end,p) : end;
                animated[i]=moves && seen && Current!=MyriadDeck.Tower;
                held[i]=moves || affects[i];
                if(affects[i])
                {
                    float dist=(from-p).sqrMagnitude;
                    if(dist<closest){audible=home.Root;closest=dist;}
                }
                if(held[i])Tenants.Freeze(home,true);
            }
            boltsClosed=boltsRaised=false;
            // 相邻但不动的一端也要收回它那半段桥。
            for(int i=0;i<48;i++)
            {
                var home=ById[layer,i];
                int doors=home.Doors;
                for(int side=1;side<=8;side<<=1)
                {
                    if((doors&side)==0)continue;
                    int other=board.LinkedRoom(i,side);
                    if(affects[i] || other<0 || affects[other])doors&=~side;
                }
                if(i==player && heldRail==null && home.Doors!=doors)ProtectThreshold(home,doors,p);
                Tenants.ReleaseBridge(home,home.Doors & ~doors);
                int folding=home.Doors & ~doors;
                home.Link(doors);
                if(Current!=MyriadDeck.Tower && folding!=0 && ShowLatch(home.Position,p))
                {
                    home.StartLatch(folding);
                    home.TickLatch(1);
                }
                if(stillBeat)
                {
                    if(animated[i] || deck==MyriadDeck.Gallery && i>=24 && i<30 && rollers[i-24]?.TurningNow==true)
                        MarkStill(home,true);
                }
                else if(animated[i])
                {
                    for(int j=0;j<stages;j++)if(deltas[j,i]!=Vector3.zero)
                    {
                        fx.Window(home.Windows,deltas[j,i].normalized,MyriadRules.ShiftSeconds);
                        break;
                    }
                }
            }
            // 两侧都按收桥前的实际板宽交接完人和物，再收合屋宽口。新墙和收桥仍在同一帧生效。
            if(deck==MyriadDeck.Gallery)FoldJoins();
            // 只在进出时发布连接，滑动中敌人已锁在屋内。
            Navigation.Refresh();
            began=Time.time;
            cueDistance=closest<324?0:closest<1764?1:2;
            if(audible)
            {
                sounds.Move(audible,cueDistance,0);
                sounds.Move(audible,cueDistance,1);
                RailSparks(p,false);
            }
        }

        private void RailSparks(Vector3 viewer,bool braking)
        {
            if(cueDistance>1 || planCount==0 || Current==MyriadDeck.Tower)return;
            if(moving!=Current && (int)moving!=(int)Current+1)return;
            // 取实际移动排的金轨根部。两端各一簇，固定在屋根以免换边时悬在旧位置。
            var op=plan[braking ? planCount-1 : 0];
            Vector3 axis=(op.Row?Vector3.right:Vector3.forward)*Mathf.Sign(op.Steps);
            Vector3 tangent=Vector3.Cross(Vector3.up,axis);
            Vector3 local=viewer-audible.position;
            Vector3 edge=axis*(Vector3.Dot(local,axis)>=0?10.04f:-10.04f);
            Vector3 post=tangent*(Vector3.Dot(local,tangent)>=0?1.29f:-1.29f);
            fx.Play(MyriadFx.Rail,audible,audible.position+edge+post+Vector3.up*.046f,axis,.53f,braking);
        }

        private void ProtectThreshold(MyriadHouse home,int doors,Vector3 p)
        {
            Vector3 local=p-home.Position;
            if(InCloset || Mathf.Abs(local.y)>=6f)return;
            bool east=Mathf.Abs(local.x)>Mathf.Abs(local.z);
            float d=east?local.x:local.z;
            int side=east?(d>0?2:8):(d>0?1:4);
            float tangent=east?local.z:local.x;
            if(Mathf.Abs(d)<9.05f || Mathf.Abs(tangent)>home.WidthAt(side)+.3f ||
                (doors&side)!=0 || (home.Doors&side)==0)return;
            if(Mathf.Abs(d)>=10f && Fall(home,true))return;
            var axis=east?Vector3.right:Vector3.forward;
            var middle=home.Position+axis*(Mathf.Sign(d)*8.68f)+Vector3.up*.07f;
            var target=middle+(east?Vector3.forward:Vector3.right)*tangent;
            if (!home.FloorBetween(target,target) || Physics.CheckCapsule(target+Vector3.up*.36f,
                target+Vector3.up*1.42f,.33f,home.ObstacleLayers,QueryTriggerInteraction.Ignore))target=middle;
            CharacterMainControl.Main.SetPosition(target);
        }

        private void Slide(MyriadHouse home,Vector3 destination)
        {
            var from=home.Position;
            if((destination-from).sqrMagnitude<.00000001f)return;
            wrapInterior=false;
            home.Relocate(destination);
            Tenants.Move(home,from,destination);
        }

        private static bool TrackInView(Vector3 at,Vector3 delta,Vector3 p,Vector2 span)
        {
            var off=NearestCopy(at,p)-p;
            return delta.x!=0 ? Mathf.Abs(off.z)<span.y : Mathf.Abs(off.x)<span.x;
        }

        // 三秒中途也可能冲近一整排或开镜。用每段开始时的轨道横距判定，同排一次接入，
        // 追到本帧的实际进度，不倒退、不在视野里重新起步。已经接入的排保持到落锁。
        private void RevealTracks(Vector3 p)
        {
            if(distantTracks==0)return;
            var span=VisibleRows(moving,p);
            for(int i=0;i<48;i++)
            {
                ulong bit=1UL<<i;
                if((distantTracks&bit)==0)continue;
                var at=start[i];
                bool pending=false;
                for(int j=0;j<stages;j++)
                {
                    var delta=deltas[j,i];
                    if(delta==Vector3.zero)continue;
                    if(!slideTrack[j,i])
                    {
                        if(TrackInView(at,delta,p,span))
                        {
                            slideTrack[j,i]=true;
                            if(stillBeat && !animated[i])MarkStill(ById[(int)moving,i],true);
                            animated[i]=true;
                        }
                        else pending=true;
                    }
                    at+=delta;
                }
                if(!pending)distantTracks&=~bit;
            }
        }

        private void TickSlide(Vector3 p)
        {
            float u=Mathf.Clamp01((Time.time-began)/MyriadRules.ShiftSeconds);
            // 近处刹轨录音带有咬锁尾声，实测主起音在第 1.69 秒。远、中档独立短录音在落锁那帧触发。
            if(!brakePlayed && audible && cueDistance==0 && Time.time-began>=MyriadRules.ShiftSeconds-1.69f)
            {
                brakePlayed=true;
                sounds.Play("R07",audible);
            }
            int layer=(int)moving;
            RevealTracks(p);
            // 到站坐标以这一帧的脚点为准。不能在落锁时跳回起鼓前选的那一圈。
            // 减晕时只在中点切排，切排后的远端仍与连续滑轨一样跟随换边。
            for(int i=0;i<48;++i)
            {
                if(!held[i])continue;
                var nearest=NearestCopy(arrive[i],p);
                arrive[i]=nearest;
                // 远排没有逐帧滑动，减晕则有半拍尚未转场。只搬此刻所在的整圈，
                // 切忌提前送到预定终点。连续轨道由下方 AlongTrack 同步。
                if(!animated[i] || stillBeat)
                {
                    var home=ById[layer,i];
                    var visible=NearestCopy(home.Position,p);
                    if(visible!=home.Position)Slide(home,visible);
                }
            }
            if(moving==MyriadDeck.Gallery)TickTurns((stillBeat ? (u<.5f?0f:1f) : u)*MyriadRules.ShiftSeconds);
            if(stillBeat)QuietSlide(u,layer);
            // 减晕只替换整排运动；两端门闸和半桥也必须连续收放。
            Hardware(layer,u,p);
            if(u<1)
            {
                if(stillBeat)return;
                int crossed=Mathf.Clamp(Mathf.FloorToInt(TrackTime(u)),0,stages-1);
                bool turn=crossed>finishedStage;
                finishedStage=crossed;
                for(int i=0;i<48;i++)
                {
                    if(!animated[i] && !(turn && held[i]))continue;
                    var point=AlongTrack(i,u);
                    Slide(ById[layer,i],NearestCopy(point,p));
                }
                return;
            }
            if(!Navigation.Ready)return;
            var board=moving==MyriadDeck.Well?Well:Gallery;
            if (moving==MyriadDeck.Gallery && loomCell>=0) inkOld=LoomHome;
            for(int j=0;j<planCount;++j)
            {
                if (moving==MyriadDeck.Gallery && loomCell>=0)
                {
                    loomEcho = MyriadLoom.Thread(board,loomCell,loomEcho,plan[j]);
                    loom.Follow(board,plan[j]);
                }
                board.Shift(plan[j]);
            }
            offset[layer]=originAfter;
            if(moving==MyriadDeck.Gallery)FinishTurns();
            for(int i=0;i<48;i++)
            {
                var home=ById[layer,i];
                if(board.CellOf(i)!=after.CellOf(i))throw new InvalidOperationException("Stale Myriad shift");
                if(held[i])Slide(home,arrive[i]);
                if(stillBeat && (animated[i] || moving==MyriadDeck.Gallery && i>=24 && i<30))MarkStill(home,false);
                Connect(home);
            }
            Navigation.Refresh();
            for(int i=0;i<48;i++)if(held[i])Tenants.Freeze(ById[layer,i],false);
            if(audible)
            {
                sounds.Latch(audible,cueDistance,brakePlayed);
                RailSparks(p,true);
                if(cueDistance<=1)
                    fx.Play(MyriadFx.Lock,audible,audible.TransformPoint(0,2.71f,9.4f),Vector3.down,.45f);
            }
            shifting=false;
            AlignHoists();
            ++beatIndex;
            bool playerOrder=slideSource==SlideSource.DrumToken && moving==MyriadDeck.Gallery;
            ItemsShifted(playerOrder);
            if(moving==MyriadDeck.Gallery)
            {
                ++hallBeats;
                if (loomCell>=0 && loomHall) RethreadLoom();
                ResolveBet();
                PairsShifted(playerOrder);
                ReopenJoins();
            }
            var rhythm=moving==MyriadDeck.Well?wellClock:galleryClock;
            // 绞盘、墨线和鼓令改变了这一层的预测。只在剩余时间不足时补齐新一轮门灯，
            // 否则保留原本的自然鼓时刻。首访尚未启动的零时钟不在这里启动。
            if(!natural && rhythm.Due>0)
                rhythm.Due=Mathf.Max(rhythm.Due,Time.time+MyriadRules.LampWarning(Pattern));
            PlanBeats(moving==MyriadDeck.Well,natural?2:0);
            after=null;
        }

        private void TickClocks(Vector3 player)
        {
            player=BeatFocus(player);
            if(shifting)TickSlide(player);
            if(pausedUntil>Time.time)
            {
                if(galleryClock.Due>0)galleryClock.Due+=Time.deltaTime;
                wellClock.Due+=Time.deltaTime;
            }
            else
            {
                // 两层同时到点，优先眼前这一层。另一层从第一槌重新算完整的提前量。
                bool nearWell=Current==MyriadDeck.Well;
                TickBeat(nearWell,player);
                TickBeat(!nearWell,player);
            }
            Rhythm active=Current==MyriadDeck.Well?wellClock:galleryClock;
            forecast=active.Beats;
            nextBeat=Current==MyriadDeck.Tower?0:active.Due;
        }
    }
}
