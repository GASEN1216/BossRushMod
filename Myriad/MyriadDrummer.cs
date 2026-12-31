using System;
using BossRush.Utils;
using UnityEngine;
using Object=UnityEngine.Object;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        private readonly int[] towerCells={0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15};
        private readonly int[] towerRooms={0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15};
        private readonly int[] towerAfter=new int[16];
        private readonly Vector3[] towerFrom=new Vector3[16], towerDelta=new Vector3[16];
        private readonly Vector3[] towerBefore=new Vector3[16];
        private readonly MyriadTowerShift[] towerOps=new MyriadTowerShift[4];
        private MyriadDrummerRules drumRules=new MyriadDrummerRules();
        private readonly Duel[] drumHands=new Duel[4];
        private readonly MyriadStickAction[] sticks=new MyriadStickAction[3];
        private readonly int[] panelTells=new int[9];
        private readonly int[] panelOrder={4,3,0,1,2,5,8,7,6};
        private readonly BoxCollider[] boards=new BoxCollider[9];
        private static readonly int PanelId=Shader.PropertyToID("_MyriadPanels");
        private readonly MaterialPropertyBlock panelInk=new MaterialPropertyBlock();
        private Duel keeper;
        private MyriadGuest guest;
        private MyriadHouse panelHouse,guestRoom;
        private Transform panelRoot;
        private MeshRenderer panelSurface;
        private BoxCollider originalFloor;
        private Vector3 panelCenter,plungeFrom,returnTo;
        private bool belowPanels;
        private float savedSight;
        private MyriadStrike guestShot,lateMallet;
        private Transform gunport,gunportBody;
        private int guestWarning;
        private MyriadFxInk guestInk;
        private static readonly int DarkGuestId=Shader.PropertyToID("_MyriadDark");
        private readonly MaterialPropertyBlock guestProps=new MaterialPropertyBlock();
        private Vector4 guestLamps;
        private bool lampsDark;
        private float panelStart,plungeAt,shoveAt,guestAt,secondSwing;
        private bool opening,foe,plunge,voluntary,oldMove,returning,deadDrum,drumHalf;
        private int powered,headHits,phase,opCount,lateFx,towerBoss,towerPlayer;
        private Vector2Int towerOffset;
        private bool towerCross,towerReduced,towerLeaves;
        private static readonly int CrossLantern=Shader.PropertyToID("_MyriadLamp");
        private static readonly int CrossLight=Shader.PropertyToID("_LightBehind");
        private readonly Vector4[] crossLamps=new Vector4[16];
        private readonly float[] crossLights=new float[16];
        private int safeTowerRooms;
        private MyriadHouse swingHouse;
        private Vector3 towerAnchor;
        partial void StrikeGreatDrum(bool doubleBeat);
        private bool TowerMoving { get { return opCount!=0 || plunge; } }
        private bool CanCounter
        {
            get { return Current==MyriadDeck.Tower && !disposed && !Traveling && !shifting && !TowerMoving &&
                !mercyPending && keeper!=null && keeper.Post.Alive && panelHouse==null && powered>0; }
        }
        private MyriadHouse TowerAt(int id) { return ById[(int)MyriadDeck.Tower,id]; }
        private void CallOutKey(string key) { var line=MyriadLines.Pair(key); CallOut(line[0],line[1]); }
        private void CallOut(string zh,string en)
        {
            battleCalls.Hold(Time.time);
            Duckov.UI.NotificationText.Push(L10n.T(zh,en));
        }

        private void GreetAtDrum(MyriadStoryData story, int plates)
        {
            if (story.Blank && plates > 0)
            {
                if (story.EndingMask == 0) CallOutKey("B01.open");
                else CallOutKey("B01.again");
                return;
            }
            // 没带空白门牌时，只说原稿开头的问候和警告。两种语言都在第一个叹号收住。
            var line = MyriadLines.Pair("B01.open");
            CallOut(line[0].Substring(0, line[0].IndexOf('！') + 1),
                    line[1].Substring(0, line[1].IndexOf('!') + 1));
        }

        partial void StartTowerActor(Duel d)
        {
            if (d.Post.Slot.Deck!=MyriadDeck.Tower) return;
            if (d.Post.Slot.Chief==MyriadChief.Drum)
            {
                keeper=d;
                WatchKeeper(d.Actor.Health);
            }
            else if (d.Post.Slot.Post==MyriadPost.Drummer) drumHands[d.Post.Slot.Member]=d;
            else return;
            d.Duty.Take(true);
            d.Duty.Stop();
        }

        partial void PlayerOpenedFire()
        {
            if (!deadDrum && !foe && Story.Rested && Current==MyriadDeck.Tower)
            {
                foe=true;
                CallOutKey("B01.rest");
            }
        }

        private void TowerMallet(Duel d)
        {
            int lost=drumRules.UpdateLife(d.Actor.Health.CurrentHealth,d.Actor.Health.MaxHealth,Time.time);
            if (lost==0) return;
            Pose(d.Actor,MyriadPose.Drop,.64f);
            if (!drumHalf && drumRules.Double)
            {
                drumHalf=true;
                sounds.DoubleMallet(true);
                CallOutKey("B01.half");
            }
            if (!mercyPending) CallOutKey("B01.lost");
            LocalizationHelper.InjectLocalization(MyriadStickAction.Key,MyriadLines.Text("B01.grab"));
            Sign(MyriadStickAction.Key,"B01.grab");
            var home=Find(Current,d.Actor.transform.position);
            for (int i=0;i<sticks.Length && lost>0;i++)
            {
                if (sticks[i]) continue;
                Vector3 target=d.Actor.transform.position+Quaternion.AngleAxis(i*120,Vector3.up)*Vector3.right*1.9f;
                Vector3 node;
                if (!Navigation.TryNearest(Current,target,4,out node)) node=d.Actor.transform.position;
                var spot=node-home.Position;
                spot.y=.31f;
                var action=NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadStickAction>(
                    home.Root,"Stick_"+i,spot,site=>
                    {
                        site.World=this;
                        site.Until=Time.time+MyriadDrummerRules.DropTime;
                        site.LandAt=Time.time+MyriadEffects.DropContact;
                        var hit=site.GetComponent<SphereCollider>();
                        hit.radius=1.65f;
                        hit.isTrigger=true;
                    });
                if (!action) throw new InvalidOperationException("Missing stick handoff");
                sticks[i]=action;
                var model=Object.Instantiate(MyriadEquipmentModels.Prefab("MyriadFinalBeat"),action.transform,false);
                // 杆尾和槌头的半径不同。落稳后两端贴地，交互球保留在原来的高度。
                model.transform.localRotation=Quaternion.Euler(-12,40+i*20,90);
                model.transform.localPosition=Vector3.down*.195f;
                model.transform.localScale=Vector3.one*1.8f;
                model.SetActive(true);
                var body=d.Actor.characterModel;
                var hand=body ? ((i&1)==0 ? body.RightHandSocket : body.LefthandSocket) : null;
                fx.Toss(home.Root,model.transform,hand ? hand.position : d.Actor.transform.position+Vector3.up*.81f);
                --lost;
            }
        }

        internal bool StickReady(MyriadStickAction site)
        {
            return site && !disposed && !deadDrum && !mercyPending && Current==MyriadDeck.Tower && !Traveling && !TowerMoving &&
                site.LandAt<=Time.time && site.Until>Time.time && site.World==this;
        }
        internal void CollectStick(MyriadStickAction site)
        {
            if (!StickReady(site) || !drumRules.PickUp(Time.time)) return;
            site.World=null;
            site.gameObject.SetActive(false);
            ++powered;
            CallOutKey("B01.hit");
        }
        private bool StrikeTower(MyriadTowerShift desired)
        {
            if (!CanCounter || !Navigation.Ready) return false;
            MyriadTowerShift active;
            if (!drumRules.StrikeBack(desired.Row,desired.Line,desired.Step,out active)) return false;
            --powered;
            // 反打打断尚未落下的槌，不能借玩家自己的移排发出原本的“送客”。
            opening=false;
            keeper.Cancel(this);
            CancelSwing();
            keeper.Cool=Time.time+3.5f;
            towerOps[0]=active;
            StartTowerShift(1,true);
            return true;
        }

        // 鼓楼桥下没有落层。收桥前先把桥上的守卫和伙伴放回自己这一侧，再锁定随屋脚点。
        private void ShelterTowerActor(CharacterMainControl actor)
        {
            if (!actor || !actor.gameObject.activeInHierarchy || actor==shotOwner || actor==companion) return;
            var at=actor.transform.position;
            if (Mathf.Abs(at.y-Height(MyriadDeck.Tower))>2f) return;
            var room=Find(MyriadDeck.Tower,at);
            var local=at-room.Position;
            bool east=Mathf.Abs(local.x)>Mathf.Abs(local.z);
            float along=east?local.x:local.z, across=east?local.z:local.x;
            if (Mathf.Abs(along)<9f || Mathf.Abs(along)>12.01f || Mathf.Abs(across)>1.8f) return;
            along=Mathf.Sign(along)*8.5f;
            across=Mathf.Clamp(across,-.94f,.94f);
            actor.SetPosition(room.Position+(east?new Vector3(along,.05f,across):new Vector3(across,.05f,along)));
            Tenants.Register(actor);
        }

        private void StartTowerShift(int count,bool byPlayer)
        {
            paper?.FinishExposure();
            ClearCrossLamps();
            CompanionBeat();
            opCount=count;
            returning=byPlayer;
            towerLocked=true;
            ProtectThreshold(Find(Current,shotOwner.transform.position),0,shotOwner.transform.position);
            if (Enemies!=null)
                foreach (var p in Enemies.Posts)
                    if (p.Home.Deck==MyriadDeck.Tower && ActivePost(p)) ShelterTowerActor(p.Actor);
            ShelterTowerActor(Chai);
            if (LevelManager.Instance) ShelterTowerActor(LevelManager.Instance.PetCharacter);
            for (int id=0;id<16;id++)
            {
                var room=TowerAt(id);
                Tenants.Freeze(room,true);
                room.Link(0);
            }
            Navigation.Refresh();
            towerAnchor=shotOwner.transform.position;
            towerPlayer=Find(MyriadDeck.Tower,towerAnchor).Id;
            towerBoss=keeper!=null && keeper.Actor ? Find(MyriadDeck.Tower,keeper.Actor.transform.position).Id : -1;
            towerCross=towerOps[0].Row!=towerOps[count-1].Row;
            towerReduced=mapData!=null && mapData.ReducedMotion;
            towerOffset=offset[(int)MyriadDeck.Tower];
            // 交点的屋先按横排求所到的列，再判断是否随该列转弯。一次算完，锁回时一起发布。
            for (int id=0;id<16;id++)
            {
                var room=TowerAt(id);
                towerBefore[id]=towerFrom[id]=room.Position;
                int cell=towerCells[id],x=0,z=0,steps=0;
                for (int i=0;i<count;i++)
                {
                    var move=towerOps[i];
                    int next=move.Destination(cell);
                    if (next==cell) continue;
                    if (move.Row) x+=move.Step;
                    else z+=move.Step;
                    cell=next;
                    ++steps;
                }
                towerAfter[id]=cell;
                if (id==towerPlayer) towerOffset-=new Vector2Int(x,z);
                if (steps!=0 && guestAt>0 && guest.Armed && room==guestRoom) guest.ShiftAway();
                towerDelta[id]=new Vector3(x*MyriadGrid.Pitch,0,z*MyriadGrid.Pitch);
            }
            var pivot=towerDelta[towerPlayer];
            for (int id=0;id<16;id++)
            {
                towerDelta[id]-=pivot;
                if (towerReduced && towerDelta[id]!=Vector3.zero) MarkStill(TowerAt(id),true);
            }
            shoveAt=Time.time;
            PushHardware(0);
            // 墨线是世界坐标，房屋在滑动时不能把旧位置继续当作炮道。
            if (guestAt>0) ClearGuestTell();
            sounds.Play("B05",shotOwner.transform.position);
            StrikeGreatDrum(drumRules.Double);
        }

        // 只给掌鼓人的单轴推排接回已有半桥和闸板动画。普通楼层另有 Hardware，
        // 十字鼓、反打和减晕承台不借此路径。桥面碰撞仍在鼓点断开、落锁才开放。
        private void PushHardware(float t)
        {
            if (returning || towerCross || towerReduced) return;
            bool show=t<1 && (t<CatchTime || t>1-CatchTime && Navigation.Ready);
            if (!show && !towerLeaves) return;
            // 首尾均留出约 13 度的下折。两块铜条顶角有厚度，接近水平时不能互相穿过，
            // 也不在封门时显示一块已经能走的平桥。正式接回仍由 Connect 一次完成。
            float open=.69f*(1-Mathf.Min(t,1-t)/CatchTime);
            for (int id=0;id<16;id++)
            {
                var room=TowerAt(id);
                if (!show) { room.StopLatch(); continue; }
                if (!towerLeaves) room.StartLatch(room.Mask);
                room.TickLatch(open);
            }
            towerLeaves=show;
        }

        // 离层时先在旧层完成本拍两轴的运动，再由 ChangeFloor 休眠居民。
        // A* 一次校验全部四层，残留一间处于插值中的房就会让下一次廊间或井底刷新失败。
        private void LeaveTowerFloor()
        {
            HideEntrance();
            opening=false;
            ClearCrossLamps();
            ClearGuest();
            keeper?.Cancel(this);
            CancelSwing();
            ClosePanels();
            // A* 若正由外部重扫，保持闸门，下一帧沿旧层锚点收尾。
            while (opCount>0 && Navigation.Ready) MoveTower(towerAnchor,true);
            towerLocked=opCount>0;
        }

        // 两轴同拍起止。每轴 3 米贯穿全程，横排先过交点，竖排随即跟上。
        // 前半程原先不同行的屋纵距至少 22.5 米，同一行横距不变。后半程对最终列反推同理。
        // 屋檐伸到约 11 米，桥已收起。把相同的玩家屋位移从每间屋减掉不改变这个间距。
        private static Vector2 TowerProgress(float t,bool cross,bool reduced)
        {
            if (reduced) return t<.5f ? Vector2.zero : Vector2.one;
            float both=Mathf.SmoothStep(0,1,t);
            if (!cross) return new Vector2(both,both);
            const float common=3f/MyriadGrid.Pitch;
            float x=common*both+(1f-common)*Mathf.SmoothStep(0,1,t*2);
            float z=common*both+(1f-common)*Mathf.SmoothStep(0,1,t*2-1);
            return new Vector2(x,z);
        }

        // 取景换圈和三秒推排分开。定镜后只改已冻结房间的整圈偏移，下一帧沿同一条轨道继续。
        // 这里的落点还可能在两格之间，寻路只在 MoveTower 落锁时一次发布。
        private void AlignTowerTrack(Vector3 player,bool settle=false)
        {
            var focus=settle ? player : TowerFocus(player);
            for (int id=0;id<16;id++)
            {
                if (id==towerPlayer) continue;
                var room=TowerAt(id);
                var dest=room.Position;
                dest.x=(float)MyriadGrid.Nearest(dest.x,focus.x,96);
                dest.z=(float)MyriadGrid.Nearest(dest.z,focus.z,96);
                if (dest==room.Position) continue;
                if (!settle && !Tenants.CanSlideTower(room,towerBefore[id],dest,player,lastTowerView,nextTowerView)) continue;
                // 只叠加整数圈，不能把插值点的舍入误差留到最终格心。
                var turn=dest-room.Position;
                towerFrom[id]+=new Vector3(Mathf.Round(turn.x/96)*96,0,Mathf.Round(turn.z/96)*96);
                Slide(room,dest);
            }
        }

        private void MoveTower(Vector3 player,bool settle=false)
        {
            towerAnchor=player;
            float t=settle ? 1f : Mathf.Clamp01((Time.time-shoveAt)/MyriadRules.ShiftSeconds);
            var step=TowerProgress(t,towerCross,towerReduced);
            if (towerReduced) QuietShade(t);
            for (int id=0;id<16;id++)
            {
                var room=TowerAt(id);
                towerBefore[id]=room.Position;
                var delta=towerDelta[id];
                var dest=towerFrom[id]+new Vector3(delta.x*step.x,0,delta.z*step.y);
                Slide(room,dest);
            }
            PushHardware(t);
            if (t<1 || !Navigation.Ready) return;
            if (settle) AlignTowerTrack(player,true);
            offset[(int)MyriadDeck.Tower]=towerOffset;
            bool crush=false;
            for (int id=0;id<16;id++)
            {
                int old=towerCells[id];
                towerCells[id]=towerAfter[id];
                towerRooms[towerCells[id]]=id;
                if (towerReduced && towerDelta[id]!=Vector3.zero) MarkStill(TowerAt(id),false);
                if (id==towerBoss && old!=towerCells[id]) crush=true;
            }
            if (crush && returning) CounterDamage(RoomShare);
            for (int id=0;id<16;id++) Connect(TowerAt(id));
            Navigation.Refresh();
            for (int id=0;id<16;id++) Tenants.Freeze(TowerAt(id),false);
            opCount=0;
            ++beatIndex;
            towerLocked=false;
            if (guestAt>0)
            {
                if (!guest.Armed) ClearGuest();
                else
                {
                    // 未推走的炮或鼓手须续上剩余的预警时间，不能在移排三秒后无预警出手。
                    guestAt+=Time.time-shoveAt;
                    ShowGuestTell();
                }
            }
            if (opening && keeper!=null && !deadDrum) IssueGuest();
            opening=false;
        }
        // 反打数值为本次接入选定的实现约定，待同机四组战斗核时长和实际受击。
        private const float HeadShare=.10f, RoomShare=.15f;
        private void CounterDamage(float fraction)
        {
            if (keeper==null || !keeper.Post.Alive) return;
            var who=keeper.Actor;
            var at=who.transform.position;
            fx.Play(MyriadFx.Crash,Root,at,(at-shotOwner.transform.position).normalized,1.2f);
            float before=who.Health.CurrentHealth;
            who.Health.Hurt(new DamageInfo(shotOwner){damageValue=who.Health.MaxHealth*fraction,
                damageType=DamageTypes.realDamage,damagePoint=at+Vector3.up*.8f,damageNormal=Vector3.down});
            ModBehaviour.DevLog("[Myriad] counter share="+fraction+" before="+before+" after="+(who && who.Health?who.Health.CurrentHealth:0));
        }

        // 九块真实碰撞板与四段边缘承重板同属房根刚体。仅室内地板顶面被遮出空洞。
        private BoxCollider Board(Vector3 p,float width,float length)
        {
            var box=panelRoot.gameObject.AddComponent<BoxCollider>();
            box.size=new Vector3(width,.4f,length);
            box.center=p+Vector3.down*.2f;
            return box;
        }
        private void Panels(MyriadHouse house,Vector3 player)
        {
            originalFloor=house.Body.transform.Find("Layout/Deck").GetComponent<BoxCollider>();
            panelSurface=house.Visual.Find("Interior").GetComponent<MeshRenderer>();
            panelHouse=house;
            Vector3 delta=player-house.Position;
            float x=Mathf.Clamp(delta.x,-5.35f,5.35f),z=Mathf.Clamp(delta.z,-5.35f,5.35f);
            panelCenter=new Vector3(x,0,z);
            panelRoot=MyriadHouse.Child(house.Body.transform,"Retracting",originalFloor.gameObject.layer);
            Board(new Vector3((x-14.5f)*.5f,0,0),5.5f+x,20);
            Board(new Vector3((x+14.5f)*.5f,0,0),5.5f-x,20);
            Board(new Vector3(x,0,(z-14.5f)*.5f),9,5.5f+z);
            Board(new Vector3(x,0,(z+14.5f)*.5f),9,5.5f-z);
            panelStart=Time.time;
            drumRules.BeginPanels(panelStart);
            for (int i=0;i<9;i++)
            {
                int p=panelOrder[i];
                var strike=MyriadStrike.Pull(new MyriadPoint(x,z),p,i);
                boards[p]=Board(Globe(strike.Origin),3,3);
                panelTells[p]=fx.Warn(strike,house.Root);
            }
            originalFloor.enabled=false;
            sounds.Play("B03",house.Position+panelCenter);
            CallOutKey("B01.floorCall");
            towerLocked=true;
            PanelCue(OnPanel(player));
        }
        private bool OpenPanel(int id)
        {
            return id>=0 && (drumRules.Removed & (1<<id))==0;
        }
        private void PanelCue(int tile)
        {
            if(!shotOwner || !OpenPanel(tile)){actionCue?.Hide();return;}
            if(actionCue==null)actionCue=new MyriadActionCue();
            actionCue.Show(false,true);
        }
        private int OnPanel(Vector3 player)
        {
            return panelHouse==null ? -1 : MyriadStrike.PanelAt(FlatPoint(player-panelHouse.Position-panelCenter));
        }
        private void TickPanels(Vector3 player)
        {
            if (plunge) { FallThrough(); return; }
            int before=drumRules.Removed;
            for (int i=0;i<9;i++)
            {
                int p=panelOrder[i];
                if (!drumRules.Withdraw(p,i,Time.time)) continue;
                WithdrawBoard(p);
            }
            if (before!=drumRules.Removed) DrawPanelOpenings();
            int tile=OnPanel(player);
            if (tile>=0 && (drumRules.Removed & (1<<tile))!=0 && !BossSkillDamageRules.IsDodging(shotOwner))
            {
                StartPlunge(false);
                return;
            }
            if (Time.time-panelStart>6.5f) ClosePanels();
            else PanelCue(tile);
        }
        private void WithdrawBoard(int p)
        {
            boards[p].enabled=false;
            fx.Cancel(panelTells[p]);
            panelTells[p]=0;
            sounds.Play("B04",panelHouse.Position+boards[p].center);
        }
        private void DrawPanelOpenings()
        {
            panelSurface.GetPropertyBlock(panelInk);
            panelInk.SetVector(PanelId,new Vector4(panelCenter.x,panelCenter.z,drumRules.Removed,1));
            panelSurface.SetPropertyBlock(panelInk);
        }
        partial void JumpPanels(ref bool jumped)
        {
            if (plunge || panelHouse==null || !shotOwner || Traveling) return;
            int id=OnPanel(shotOwner.transform.position);
            if (!OpenPanel(id) || !drumRules.OpenForDive(id)) return;
            WithdrawBoard(id);
            DrawPanelOpenings();
            jumped=true;
            StartPlunge(true);
        }
        private void StartPlunge(bool chosen)
        {
            actionCue?.Hide();
            plunge=true;
            voluntary=chosen;
            plungeFrom=shotOwner.transform.position;
            plungeAt=Time.time;
            oldMove=shotOwner.movementControl.MovementEnabled;
            shotOwner.movementControl.MovementEnabled=false;
            shotOwner.SetMoveInput(Vector3.zero);
            sounds.Play("V01",plungeFrom);
            sounds.Play("V02",shotOwner.transform);
            returnTo=chosen && keeper!=null && keeper.Actor?keeper.Actor.transform.position:plungeFrom;
        }
        private void BeneathBoards(bool below)
        {
            if (below==belowPanels) return;
            // 已由真实板孔让出视线。穿板阶段停用常规头顶开圈，防止整块楼面和承柱被剜掉。
            if (below) savedSight=Library.Material.GetFloat(SightId);
            Library.Material.SetFloat(SightId,below?0f:savedSight);
            belowPanels=below;
        }
        private void FallThrough()
        {
            float t=Time.time-plungeAt;
            float u=Mathf.Clamp01(t/1.55f);
            float h=voluntary ? 3.2f*t-9.5f*t*t : -9.5f*t*t;
            if (voluntary && keeper!=null && keeper.Actor) returnTo=keeper.Actor.transform.position;
            // 上下两段共用穿井的光雾。对接前后完全遮蔽一小段，留足末段看清头顶与着地。
            bool under=u<.63f && h<-.45f;
            float mist=Mathf.SmoothStep(0,1,(t-(voluntary?.45f:.26f))/(voluntary?.38f:.57f))*
                       Mathf.SmoothStep(1,0,(t-1.07f)/.29f);
            var cam=GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
            BeneathBoards(under);
            shotOwner.SetPosition(u<.63f ? plungeFrom+Vector3.up*h :
                returnTo+Vector3.up*(7.6f*(1-u*u)/(1-.63f*.63f)));
            veil?.Show(cam,mist,t);
            if (u<1) return;
            bool strike=drumRules.Land(voluntary,Time.time);
            ClosePanels();
            if (!strike || keeper==null) return;
            keeper.Duty.Stop();
            keeper.Duty.Lock(true);
            CallOutKey("B01.fall");
            if (++headHits==3) Stamp(5);
            CounterDamage(HeadShare);
        }
        private void ClosePanels()
        {
            if (panelHouse==null) return;
            actionCue?.Hide();
            if (originalFloor) originalFloor.enabled=true;
            if (panelRoot) { panelRoot.gameObject.SetActive(false); Object.Destroy(panelRoot.gameObject); }
            if (panelSurface)
            {
                panelSurface.GetPropertyBlock(panelInk);
                panelInk.SetVector(PanelId,Vector4.zero);
                panelSurface.SetPropertyBlock(panelInk);
            }
            for (int i=0;i<9;i++) fx.Cancel(panelTells[i]);
            drumRules.EndPanels();
            panelHouse=null;
            if (plunge)
            {
                BeneathBoards(false);
                veil?.Show(null,0,0);
            }
            if (plunge && shotOwner)
            {
                shotOwner.movementControl.MovementEnabled=oldMove;
                Vector3 pos=returnTo;
                if (Navigation.Ready)
                {
                    Vector3 safe;
                    if (Navigation.TryNearest(MyriadDeck.Tower,pos+Vector3.right*.9f,3.8f,out safe)) pos=safe;
                }
                pos.y=Height(MyriadDeck.Tower)+.04f;
                shotOwner.SetPosition(pos);
                sounds.Stop("V02",shotOwner.transform);
                fx.Play(MyriadFx.Land,Root,pos,Vector3.up,.68f);
            }
            plunge=false;
            towerLocked=false;
            if (keeper!=null) keeper.Cool=Time.time+2;
        }

        private void DoubleStrike(Vector3 player)
        {
            var d=keeper;
            var at=d.Actor.transform.position;
            swingHouse=Find(Current,at);
            var point=FlatPoint(at-swingHouse.Position);
            var axis=FlatPoint(player-at);
            if (axis.Length<=.1f) axis=new MyriadPoint(1,0);
            var strike=MyriadStrike.Aim(MyriadMove.FirstMallet,point,axis);
            if (!Telegraph(d,swingHouse,strike,player)) return;
            lateMallet=MyriadStrike.Aim(MyriadMove.LateMallet,point,axis);
            Pose(d.Actor,MyriadPose.Double,lateMallet.Delay+.28f);
            lateFx=fx.Warn(lateMallet,swingHouse.Root);
            secondSwing=Time.time+lateMallet.Delay;
            d.Duty.Stop();
            d.Duty.Lock(true);
            CallOutKey("B01.swingCall");
        }
        private void CancelSwing()
        {
            if (lateFx!=0) fx.Cancel(lateFx);
            lateFx=0;
            secondSwing=0;
            if (keeper!=null) keeper.Duty.Lock(false);
        }

        // 与地面墨线共用本拍的覆盖范围，在原有门灯上标出三间安全屋。只改两项光照，
        // 不覆盖本趟已经打灭的灯芯、窗影等状态。预警时不分配额外灯光或绘制器。
        private void WarnCrossLamps(MyriadHouse home,MyriadStrike strike)
        {
            ClearCrossLamps();
            for (int id=0;id<16;id++)
            {
                var room=TowerAt(id);
                var lamps=room.Lamps;
                lamps.GetPropertyBlock(guestProps);
                bool safe=!strike.Covers(FlatPoint(room.Position-home.Position));
                if (safe)
                {
                    safeTowerRooms|=1<<id;
                    crossLights[id]=guestProps.HasFloat(CrossLight) ? guestProps.GetFloat(CrossLight) :
                        lamps.sharedMaterial.GetFloat(CrossLight);
                    guestProps.SetFloat(CrossLight,2.2f*crossLights[id]);
                }
                else
                {
                    crossLamps[id]=guestProps.GetVector(CrossLantern);
                    var point=MyriadKits.LanternPoint(room.RailLamps,0);
                    guestProps.SetVector(CrossLantern,new Vector4(point.x,point.y,point.z,-1));
                }
                lamps.SetPropertyBlock(guestProps);
            }
        }

        private void ClearCrossLamps()
        {
            if (safeTowerRooms==0) return;
            for (int id=0;id<16;id++)
            {
                var lamps=TowerAt(id).Lamps;
                if (!lamps) continue;
                lamps.GetPropertyBlock(guestProps);
                if ((safeTowerRooms&(1<<id))!=0) guestProps.SetFloat(CrossLight,crossLights[id]);
                else guestProps.SetVector(CrossLantern,crossLamps[id]);
                lamps.SetPropertyBlock(guestProps);
            }
            safeTowerRooms=0;
        }

        // 下面的楼层一挪，推排就要等它落锁，地上的墨却早散了。先收回来，落锁后重新起手。落槌不看挪排，照常砸完。
        private void HoldShove()
        {
            if (keeper==null || !keeper.Tell.Pending || keeper.Tell.Strike.Move==MyriadMove.FirstMallet) return;
            opening=false;
            keeper.Cancel(this);
            keeper.Cool=Mathf.Max(keeper.Cool,Time.time+1f);
        }

        private void PushTower(Vector3 player,bool visitor)
        {
            var home=Find(Current,player);
            int cell=towerCells[home.Id],row=cell/4,col=cell%4;
            Vector3 local=player-home.Position;
            bool along=Mathf.Abs(local.x)<=Mathf.Abs(local.z);
            Vector3 axis=along?Vector3.right:Vector3.forward;
            int sign=along?(local.x<0?-1:1):(local.z<0?-1:1);
            MyriadStrike push;
            if (drumRules.Double)
            {
                // 在玩家所在屋的坐标系里留一条不动的列（或行），另一方向只动一排。
                var cross=new MyriadCross(0,0,!along);
                push=MyriadStrike.Both(default,cross);
                int n=0;
                for (int i=0;i<4;i++)
                    if ((cross.Rows&(1<<i))!=0) towerOps[n++]=new MyriadTowerShift(true,(row+i)&3,sign);
                for (int i=0;i<4;i++)
                    if ((cross.Cols&(1<<i))!=0) towerOps[n++]=new MyriadTowerShift(false,(col+i)&3,sign);
            }
            else
            {
                push=MyriadStrike.Push(default,FlatPoint(axis),0,1.5f);
                towerOps[0]=new MyriadTowerShift(along,along?row:col,sign);
            }
            if (!Telegraph(keeper,home,push,player))
            {
                keeper.Cool=Time.time+.45f;
                return;
            }
            if (push.Move==MyriadMove.Cross) WarnCrossLamps(home,push);
            keeper.Duty.Stop();
            keeper.Duty.Lock(true);
            Pose(keeper.Actor,drumRules.Double?MyriadPose.Double:MyriadPose.Drum,push.Delay+.2f);
            opening=visitor;
            if (visitor) CallOutKey("B01.guestCall");
            else CallOutKey("B01.pushCall");
        }

        private void ClearGuestTell()
        {
            if (guestWarning!=0) fx.Cancel(guestWarning);
            guestWarning=0;
            guestInk?.Dispose();
            guestInk=null;
        }

        private void ShowGuestTell()
        {
            if (guest.Red) guestWarning=fx.Lamps(guestRoom.Lamps,Mathf.Max(.05f,guestAt-Time.time));
            else
            {
                // 柱子后面炮打不着，地上那一片也不涂红。
                Vector3 mouth=guestRoom.Position+Globe(guestShot.Origin);
                guestInk=new MyriadFxInk(guestRoom.Root,guestShot,FlatPoint(shotOwner.transform.position-guestRoom.Position),
                    p => Cover(mouth,new Vector3(p.x,mouth.y,p.z)));
                guestInk.Charge(guestShot.Delay+Time.time-guestAt);
            }
        }

        private void ClearGuest()
        {
            guestAt=0;
            ClearGuestTell();
            if (lampsDark && guestRoom!=null && guestRoom.Lamps)
            {
                guestRoom.Lamps.GetPropertyBlock(guestProps);
                guestProps.SetVector(DarkGuestId,guestLamps);
                guestRoom.Lamps.SetPropertyBlock(guestProps);
            }
            lampsDark=false;
            if (gunport) gunport.gameObject.SetActive(false);
            if (gunportBody) gunportBody.gameObject.SetActive(false);
        }

        private void ShowGuestCannon(Vector3 start,Vector3 toward)
        {
            guestRoom.Lamps.GetPropertyBlock(guestProps);
            guestLamps=guestProps.GetVector(DarkGuestId);
            guestProps.SetVector(DarkGuestId,Vector4.one);
            guestRoom.Lamps.SetPropertyBlock(guestProps);
            lampsDark=true;
            if (!gunport)
            {
                gunport=MyriadHouse.Child(guestRoom.Root,"DoorCannon");
                gunport.gameObject.AddComponent<MeshFilter>().sharedMesh=Library.MeshFor("gunport");
                gunport.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Library.Material;
                // 同 guest_tools 的炮台、轮架和炮管。碰撞跟随屋体刚体，移排撤招时与炮身一起收回。
                gunportBody=MyriadHouse.Child(guestRoom.Body.transform,"DoorCannonHull",6);
                var stand=gunportBody.gameObject.AddComponent<BoxCollider>();
                stand.center=new Vector3(0,.317f,0);
                stand.size=new Vector3(1.33f,.634f,1.596f);
                var axle=gunportBody.gameObject.AddComponent<BoxCollider>();
                axle.center=new Vector3(0,.75f,-.18f);
                axle.size=new Vector3(1.46f,.86f,.82f);
                var barrel=gunportBody.gameObject.AddComponent<CapsuleCollider>();
                barrel.direction=2;
                barrel.center=new Vector3(0,1.1f,.06f);
                barrel.radius=.35f;
                barrel.height=1.8f;
            }
            gunport.SetParent(guestRoom.Root,false);
            gunport.position=start;
            gunport.rotation=Quaternion.LookRotation(toward);
            gunportBody.SetParent(guestRoom.Body.transform,false);
            gunportBody.localPosition=gunport.localPosition;
            gunportBody.localRotation=gunport.localRotation;
            gunportBody.gameObject.SetActive(true);
            gunport.gameObject.SetActive(true);
        }

        private void IssueGuest()
        {
            int mask=0;
            for (int i=0;i<4;i++) if (drumHands[i]!=null && ActivePost(drumHands[i].Post)) mask|=1<<i;
            bool red=(mask&(mask-1))!=0 && Rng.Next(2)==1;
            guest=new MyriadGuest(red,mask);
            var point=shotOwner.transform.position;
            var room=Find(Current,point);
            // 从实际推到门前的一排挑客房。跨边的相邻编号可能仍在 72 米外，不能隔墙开炮。
            ClearGuest();
            guestRoom=null;
            float best=float.MaxValue;
            for (int id=0;id<16;id++)
            {
                var candidate=TowerAt(id);
                if (candidate==room || Mathf.Abs((candidate.Position-room.Position).sqrMagnitude-576)>.1f) continue;
                Vector3 towardPlayer=(room.Position-candidate.Position).normalized;
                float score=(candidate.Position+towardPlayer*8.4f-point).sqrMagnitude;
                if (towerDelta[id]==Vector3.zero) score+=1000;
                if (score>=best) continue;
                best=score;
                guestRoom=candidate;
            }
            if (guestRoom==null) return;
            var toward=(room.Position-guestRoom.Position).normalized;
            var start=guestRoom.Position+toward*8.4f;
            var tangent=Vector3.Cross(Vector3.up,toward);
            if (red)
            {
                int placed=0;
                for (int i=0;i<4;i++)
                {
                    if ((guest.DrummerMask&(1<<i))==0) continue;
                    Duel hand=drumHands[i];
                    hand.Actor.SetPosition(start+tangent*(placed++==0?.64f:-.64f)+Vector3.up*.045f);
                    Tenants.Register(hand.Actor);
                    hand.Duty.Take(true);
                    hand.Duty.Stop();
                    hand.Axis=point+Vector3.up;
                }
            }
            else
            {
                var aim=point-start;
                aim.y=0;
                ShowGuestCannon(start,aim.normalized);
                start+=aim.normalized*.96f;
            }
            guestShot=MyriadStrike.Aim(red?MyriadMove.Visitors:MyriadMove.Cannon,
                FlatPoint(start-guestRoom.Position),FlatPoint(point-start),30);
            if (!red) guestShot=Fit(guestShot,guestRoom.Position);
            guestAt=Time.time+guestShot.Delay;
            ShowGuestTell();
        }

        private void TickGuest(Vector3 player)
        {
            if (guestAt<=0) return;
            if (Time.time<guestAt)
            {
                if (!guest.Red) guestInk?.Charge(guestShot.Delay+Time.time-guestAt);
                else for (int i=0;i<4;i++)
                    if ((guest.DrummerMask&(1<<i))!=0 && ActivePost(drumHands[i].Post))
                        drumHands[i].Actor.SetAimPoint(drumHands[i].Axis);
                return;
            }
            ClearGuest();
            if (!guest.Armed) return;
            if (guest.Red)
            {
                for (int i=0;i<4;i++)
                    if ((guest.DrummerMask&(1<<i))!=0 && ActivePost(drumHands[i].Post))
                        FireAt(drumHands[i],drumHands[i].Axis);
            }
            else
            {
                Vector3 at=guestRoom.Position+Globe(guestShot.Origin);
                fx.Play(MyriadFx.Crash,guestRoom.Root,at+Vector3.up*1.1f,Globe(guestShot.Axis),.7f);
                if (guestShot.Covers(FlatPoint(player-guestRoom.Position)) && !Cover(at,player) &&
                    !BossSkillDamageRules.IsDodging(shotOwner) && impacts.Accept(Time.time))
                    BossSignatureStrike.Heavy(keeper.Actor,guestShot.HeavyDamage,1,at);
            }
        }

        partial void TickTower(Vector3 player)
        {
            if (safeTowerRooms!=0 && (keeper==null || !keeper.Tell.Pending)) ClearCrossLamps();
            if (Current!=MyriadDeck.Tower || Traveling) return;
            if (opCount>0) return;
            if (deadDrum || keeper==null || !ActivePost(keeper.Post)) return;
            var d=keeper;
            d.Duty.Take(true);
            bool openingShot=!KeeperAnnounced || HoldingKeeper;
            foreach (var hand in drumHands)
                if (hand!=null && ActivePost(hand.Post)) hand.Duty.Take(openingShot || !foe || guestAt>0);
            if (openingShot) return;
            if (!foe)
            {
                if (Story.Rested) return;
                foe=true;
                d.Cool=Time.time+2;
                GreetAtDrum(Story, MyriadItemRuntime.Count(BossRushItemIds.MyriadKuangPlaque));
            }
            for (int i=0;i<sticks.Length;i++)
            {
                var site=sticks[i];
                if (site && site.World==this && Time.time>=site.Until)
                {
                    site.World=null;
                    site.gameObject.SetActive(false);
                }
            }
            TowerMallet(d);
            if (AwaitKeeper(d)) return;
            if (panelHouse!=null) { TickPanels(player);return; }
            if (Time.time<drumRules.StunnedUntil) return;
            TickGuest(player);
            if (guestAt>0) return;
            if (d.Tell.Pending)
            {
                bool first=d.Tell.Strike.Move==MyriadMove.FirstMallet;
                if (!first && (shifting || !Navigation.Ready)) return;
                Vector3 source=first?d.Actor.transform.position:player;
                if (!ResolveTell(d,player,source)) return;
                if (first) { sounds.Play("B01",source); StrikeGreatDrum(drumRules.Double); }
                else
                {
                    d.Duty.Lock(false);
                    StartTowerShift(d.Tell.Strike.Move==MyriadMove.Cross?4:1,false);
                }
                d.Cool=Time.time+3;
                return;
            }
            if (secondSwing>0)
            {
                if (Time.time<secondSwing) return;
                var at=swingHouse.Position+Globe(lateMallet.Origin);
                sounds.Play("B02",at);
                StrikeGreatDrum(drumRules.Double);
                if (lateMallet.Covers(FlatPoint(player-swingHouse.Position)) && !Cover(at,player) && impacts.Accept(Time.time))
                    BossSignatureStrike.Heavy(d.Actor,lateMallet.HeavyDamage,1,at);
                CancelSwing();
                return;
            }
            d.Duty.Lock(false);
            var dist=(player-d.Actor.transform.position).sqrMagnitude;
            if (dist>10)
            {
                if (Navigation.Ready) d.Duty.Go(player,true);
            }
            else if (d.Duty.Moving) d.Duty.Stop();
            if (Time.time<d.Cool || shifting || !Navigation.Ready || dist>27*27) return;
            d.Cool=Time.time+.55f;
            int move=phase++%4;
            if (move==2) Panels(Find(Current,player),player);
            else if (move==3 && dist<4*4) DoubleStrike(player);
            else PushTower(player,move==1);
        }

        partial void TowerVictory()
        {
            WatchKeeper(null);
            deadDrum=true;
            StopTower();
            YieldAtDrum(Story, MyriadItemRuntime.Count(BossRushItemIds.MyriadKuangPlaque));
        }

        private void YieldAtDrum(MyriadStoryData story, int plates)
        {
            if (story.Blank && plates > 0)
            {
                CallOutKey("B01.down");
                return;
            }
            // 只留下原稿的认输句。未领、已用掉门牌或换路之后，不暗示还能钉白牌。
            var line = MyriadLines.Pair("B01.down");
            var zh = line[0].IndexOf('。');
            var en = line[1].IndexOf(" Nail ", System.StringComparison.Ordinal);
            if (zh >= 0 && en > 0) CallOut(line[0].Substring(0, zh + 1), line[1].Substring(0, en));
        }
        partial void StopTower()
        {
            ClearCrossLamps();
            HideEntrance();
            ClosePanels();
            CancelSwing();
            foreach (var entry in sticks)
                if (entry) { entry.World=null;entry.gameObject.SetActive(false); }
            if (sounds!=null) sounds.DoubleMallet(false);
            foreach (var h in drumHands) if (h!=null) h.Duty.Take(false);
            towerLocked=opCount!=0;
            powered=0;
            ClearGuest();
            keeper=null;
        }
    }

    public sealed class MyriadStickAction : BossRushBuildingInteractableBase
    {
        internal const string Key="BossRush_Myriad_B01.grab";
        internal MyriadWorld World;
        internal float Until,LandAt;
        protected override string InteractNameKey { get { return Key; } }
        protected override string LogPrefix { get { return "[Myriad] "; } }
        protected override bool IsBuildingInteractable() { return World!=null && World.StickReady(this); }
        protected override void OnInteractCompleted() { World?.CollectStick(this); }
    }
}
