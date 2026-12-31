using System;
using BossRush.Utils;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Ink=BossRush.BossRushHudColors;

namespace BossRush
{
    // 两段短暂交互共用一笔屏幕提示。离开窗口后整棵停用，不接管输入、光标或焦点。
    internal sealed class MyriadActionCue
    {
        private readonly Canvas canvas;
        private readonly Image brush,seal;
        private readonly TextMeshProUGUI key,verb;
        private InputAction interact;
        private string scheme,path;
        private int index;
        private bool chinese,rope,bright;

        internal MyriadActionCue()
        {
            canvas=BossRushUI.CreateCanvasRoot("MyriadActionCue",BossRushUILayers.Hud,false);
            canvas.gameObject.SetActive(false);
            canvas.gameObject.AddComponent<MyriadChiefVisibility>().canvas=canvas;
            brush=ZombieModeUIHelper.CreateRect("Ink",canvas.transform,new Vector2(.5f,.335f),
                new Vector2(240,62)).AddComponent<Image>();
            brush.sprite=BossRushInkSkin.GetBrushSprite();
            brush.type=Image.Type.Sliced;
            brush.color=Ink.Header;
            brush.raycastTarget=false;
            seal=ZombieModeUIHelper.CreateRect("Cap",brush.transform,new Vector2(.5f,.5f),
                new Vector2(40,38)).AddComponent<Image>();
            seal.sprite=BossRushInkSkin.GetSealSprite();
            seal.raycastTarget=false;
            key=Label("Key",seal.transform,21);
            verb=Label("Verb",brush.transform,23);
        }

        private static TextMeshProUGUI Label(string name,Transform parent,float size)
        {
            var text=ZombieModeUIHelper.CreateText(name,parent,"",size,Vector2.zero,new Vector2(220,40),
                TextAlignmentOptions.Center,Ink.TextPrimary);
            text.raycastTarget=text.richText=false;
            text.enableWordWrapping=false;
            text.margin=Vector4.zero;
            text.fontStyle=FontStyles.Bold;
            text.enableAutoSizing=true;
            text.fontSizeMin=15;
            text.fontSizeMax=size;
            return text;
        }

        internal void Show(bool line,bool ready)
        {
            // 与官方 InputIndicator 同源。切设备或恢复暂停时重新选组，改键后读取 effectivePath。
            var player=GameManager.MainPlayerInput;
            if(!player || !player.actions){Hide();return;}
            bool opening=!canvas.gameObject.activeSelf;
            if(opening || scheme!=player.currentControlScheme ||
                interact==null || interact.actionMap.asset!=player.actions)
            {
                scheme=player.currentControlScheme;
                interact=player.actions.FindAction("Interact");
                if(interact==null || interact.bindings.Count==0){Hide();return;}
                index=string.IsNullOrEmpty(scheme)?0:Mathf.Max(0,interact.GetBindingIndex(InputBinding.MaskByGroup(scheme)));
            }
            string current=interact.bindings[index].effectivePath;
            if(opening)canvas.gameObject.SetActive(true);
            if(path!=current || chinese!=L10n.IsChinese || rope!=line || opening)
            {
                path=current;
                chinese=L10n.IsChinese;
                rope=line;
                key.text=string.IsNullOrEmpty(path)?"":interact.GetBindingDisplayString(index);
                verb.text=MyriadLines.Text(line?"EX04.action":"ACT.well");
                bool bound=key.text.Length>0;
                seal.gameObject.SetActive(bound);
                float k=bound?Mathf.Clamp(key.preferredWidth+22,40,178):0;
                float v=Mathf.Clamp(verb.preferredWidth+4,70,176);
                float gap=bound?10:0;
                brush.rectTransform.sizeDelta=new Vector2(k+gap+v+88,62);
                seal.rectTransform.sizeDelta=new Vector2(k,38);
                seal.rectTransform.anchoredPosition=Vector2.left*((v+gap)*.5f);
                key.rectTransform.sizeDelta=new Vector2(Mathf.Max(0,k-10),38);
                verb.rectTransform.sizeDelta=new Vector2(v,40);
                verb.rectTransform.anchoredPosition=Vector2.right*((k+gap)*.5f);
            }
            if(opening || bright!=ready)
            {
                bright=ready;
                seal.color=ready?Ink.WarningText:Ink.AccentFill;
                key.color=ready?Ink.TextOnAccent:Ink.TextPrimary;
                verb.color=ready?Ink.WarningText:Ink.TextPrimary;
            }
        }

        internal void Hide()
        {
            if(canvas && canvas.gameObject.activeSelf)canvas.gameObject.SetActive(false);
        }
        internal void Dispose()
        {
            Hide();
            if(canvas)UnityEngine.Object.Destroy(canvas.gameObject);
        }
    }

    internal sealed partial class MyriadWorld
    {
        private MyriadActionCue actionCue;
        private const float CatchReach=.85f;
        private const float CatchHeight=1.1f;
        private Vector3 CatchOffset { get { return rider.transform.position+Vector3.up*CatchHeight-knot.position; } }
        private void RopeCue()
        {
            Vector3 delta=CatchOffset;
            if(delta.y < -CatchReach || heavyWarning){actionCue?.Hide();return;}
            if(actionCue==null)actionCue=new MyriadActionCue();
            actionCue.Show(true,delta.sqrMagnitude<=CatchReach*CatchReach);
        }

        private enum Ride { None, Fall, Pulled, Hoist, Tower, Loop }
        private Ride ride;
        private Departure loopArea;
        private Transform knot, cabin, ropeGuide, pullLine;
        private MyriadHoistAction waiting;
        private float waitLimit;
        private MyriadHouse shaftRoom, sightWell;
        private Vector3 throat;
        private float clearWidth;
        private void CheckRide()
        {
            if(shifting)TrackHoists();
            if(!waiting)return;
            if(!CanRide(waiting) || Time.time>waitLimit){waiting=null;return;}
            if(!Navigation.Ready || TowerMoving)return;
            var site=waiting;
            waiting=null;
            RideFrom(site);
        }

        private void Aperture(MyriadHouse room,Vector3 at,float width)
        {
            shaftRoom=room;
            throat=at;
            clearWidth=width;
        }

        private void SetAperture(float amount)
        {
            if(shaftRoom!=null)shaftRoom.OpenShaft(throat,clearWidth*Mathf.SmoothStep(0,1,amount));
        }
        private readonly Transform[] buckets=new Transform[3];
        // 停靠层随升斗编号保留，不随某间廊屋改号。0 井底、1 廊间、3 檐上。
        private readonly int[] docks=new int[3];
        private readonly Vector3[] dockFrom=new Vector3[3], dockTo=new Vector3[3];
        private int trackingHoists=-1;
        private readonly MyriadHoistAction[,] stops=new MyriadHoistAction[3,4];
        private const int CentralHoist=26;
        private static readonly int[] LiftIds={CentralHoist,34,46};
        private static readonly Vector3 TowerCall=new Vector3(-2.54f,.85f,-3.48f);
        private MyriadSunveil veil;
        private CharacterMainControl rider;
        private bool wasMobile, withFriend, canCatch, passage, heavyWarning;
        private Vector3 takeoff, arriveAt, knotRest;
        private MyriadDeck fromDeck, toDeck;
        private float air, impulse, heldInVeil;
        private bool PreparingLanding { get { return (ride==Ride.Fall && fromDeck==MyriadDeck.Well || ride==Ride.Loop) && !passage; } }
        private int ropeRoom;
        private const float Storey=12f;
        internal bool Traveling { get { return ride!=Ride.None || heldRail!=null; } }
        partial void WellJumped(bool withChai);

        private Transform Rig(MyriadHouse house,string mesh,Vector3 at)
        {
            var t=MyriadHouse.Child(house.Visual,mesh);
            t.localPosition=at;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=Library.MeshFor(mesh);
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Library.Material;
            return t;
        }

        private MyriadHoistAction AddRide(MyriadHouse house,string command,Vector3 point,float radius,int id=-1)
        {
            var marker=NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadHoistAction>(
                house.Root,"Cross_"+command+"_"+id,point,action=>
                {
                    action.World=this;
                    action.Room=house;
                    action.Command=command;
                    action.Number=id;
                    var hit=action.GetComponent<SphereCollider>();
                    hit.isTrigger=true;
                    hit.radius=radius;
                });
            if(!marker)throw new InvalidOperationException("Myriad hoist action "+command);
            return marker;
        }

        // 井口原横梁位于 z=2.5，柱头在 z=2.9。挑枋同时压住两处，支柱接井栏原石座。
        private void InstallBeam(MyriadHouse house)
        {
            Utensil(house.Visual,"WellTrestle",Vector3.zero,g=>
            {
                for(int s=-1;s<=1;s+=2)
                {
                    float x=s*1.9f;
                    g.Rail(x,2.135f,2.9f,.184f,1.80f,.184f,0x482327);
                    g.Rail(x,2.995f,2.684f,.31f,.177f,.806f,0x692E23);
                    g.Rail(1.6f*s,2.73f,2.70f,.144f,1.09f,.143f,0x502624,3,-27,35*s);
                    g.Rail(x,1.49f,2.9f,.206f,.112f,.206f,0x925832,1);
                    g.Rail(x,2.850f,2.9f,.206f,.071f,.206f,0xC98944,1);
                }
            });
        }

        private void InstallGuide(MyriadHouse house)
        {
            // 原绳三股绕线的顶端在原点以上 6.21 米。铜衬双叉夹住绳芯，提起前向后翻开。
            ropeGuide=Utensil(house.Visual,"RopeFork",new Vector3(knotRest.x,3.275f,2.5f),g=>
            {
                for(int s=-1;s<=1;s+=2)
                {
                    float x=s*.161f;
                    g.Rail(x,-.502f,-1.25f,.104f,.126f,2.72f,0x50222A,3,-21.9f);
                    g.Rail(x,-.998f,-2.49f,.166f,.20f,.283f,0xBA773B,1,-21.9f);
                    g.Rail(x,-.878f,-2.186f,.128f,.15f,.083f,0xB18251,1,-21.9f);
                    g.Rail(x,-.130f,-.331f,.18f,.189f,.236f,0x493935,1,-21.9f);
                }
            });
            pullLine=Utensil(house.Visual,"HempLine",new Vector3(knotRest.x,12,0),g=>
            {
                g.Rail(-.018f,-.5f,0,.041f,1,.053f,0x8A5B3D);
                g.Rail(.018f,-.5f,0,.038f,1,.056f,0xBE8955);
            });
            // 视线让位只裁地板和遮挡物，不能裁掉握环上方的绳股。
            KeepRope(knot);
            KeepRope(pullLine);
            KeepRope(ropeGuide);
            ReelLine(0,0);
        }

        private void KeepRope(Transform part)
        {
            RigSight(part,0f);
        }

        private void RigSight(Transform part,float amount)
        {
            var renderer=part.GetComponent<MeshRenderer>();
            if(!renderer)return;
            renderer.GetPropertyBlock(motionBlock);
            motionBlock.SetFloat(SightId,amount);
            renderer.SetPropertyBlock(motionBlock);
            motionBlock.Clear();
        }

        private void ReelLine(float rise,float t)
        {
            // 细牵索收进上一层，拉手与三股粗绳保持原尺寸，握点不随收线缩放。
            if(ropeGuide)ropeGuide.localRotation=Quaternion.Euler(96*Mathf.SmoothStep(0,1,t/.62f),0,0);
            if(pullLine)pullLine.localScale=new Vector3(1,Mathf.Max(.001f,12-knotRest.y-6.19f-rise),1);
        }

        internal void InstallRides()
        {
            foreach(var act in new[]{"well","up","down","go","out","rail"})Sign("BossRush_Myriad_ACT."+act,"ACT."+act);
            veil=new MyriadSunveil();
            foreach(var home in Rooms)
            {
                if(home.Front=="hall36" || home.Front=="hall37" || home.Front=="well13")
                    for(int side=0;side<4;side++)
                        AddRide(home,"well",Quaternion.Euler(0,90*side,0)*new Vector3(0,.77f,side%2==0?3f:2.04f),2.04f,side);
                if(home.Front=="roof08")AddRide(home,"well",new Vector3(0,.8f,3.48f),1.81f);
                if(home.Front=="roof10")AddRide(home,"well",new Vector3(-8.12f,.77f,0),1.31f,4);
            }
            // 横梁垂绳。桁架与拉手跟着屋子走，抓取按真实空间距离判断。
            ropeRoom=Rng.Next(2)==0?36:38;
            knotRest=new Vector3(.14f,-4,0);
            var ropeHome=ById[(int)MyriadDeck.Gallery,ropeRoom];
            knot=Rig(ropeHome,"lifeline",knotRest);
            foreach(var house in Rooms)
                if(house!=null && house.Front=="hall37")InstallBeam(house);
            InstallGuide(ropeHome);
            for(int i=0;i<3;i++)
            {
                var home=ById[(int)MyriadDeck.Well,LiftIds[i]];
                buckets[i]=Rig(home,"hoist",new Vector3(0,.045f,0));
                stops[i,0]=AddRide(home,"up",Vector3.up*.8f,1.6f,i);
            }
            // 上鼓楼和普通升降同在中央升斗。左侧绞盘挂鼓，按键范围与板心的升降、撤离区分开。
            var central=ById[(int)MyriadDeck.Well,CentralHoist];
            // 井底板心的撤离绞盘比上行点低 22 厘米，独立检索总会抢走普通上行。
            // 两项共用原生菜单，默认升一层，选中“一口气升到顶”后才按 EX-5 校验停鼓。
            var lift=stops[0,0];
            foreach(var area in departures)
            {
                if(area.Route!=5 || !area.Request)continue;
                var group=NPCInteractionGroupHelper.PrepareGroupedInteractionOwner(lift,"[Myriad]");
                if(group==null)throw new InvalidOperationException("Myriad central hoist menu");
                var request=area.Request;
                request.GetComponent<Collider>().enabled=false;
                request.MarkerActive=false;
                request.transform.localPosition=lift.transform.localPosition;
                if(!group.Contains(request))group.Add(request);
            }
            var drum=MyriadHouse.Child(central.Visual,"CallDrum");
            drum.localPosition=new Vector3(-3f,2.84f,-1.68f);
            drum.localRotation=Quaternion.Euler(-23.5f,0,0);
            drum.localScale=Vector3.one*.298f;
            drum.gameObject.AddComponent<MeshFilter>().sharedMesh=Library.HoistDrum();
            drum.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Library.Material;
            var body=MyriadHouse.Child(central.Body.transform,"CallDrum",6);
            body.localPosition=drum.localPosition;
            body.localRotation=drum.localRotation;
            body.gameObject.AddComponent<BoxCollider>().size=new Vector3(1.21f,.66f,1.21f);
            AddRide(central,"go",TowerCall,1.68f);
            AddRide(ById[(int)MyriadDeck.Tower,0],"out",Vector3.back*6+Vector3.up*.85f,1.7f);
            AlignHoists();
            InputManager.OnInteractButtonDown+=CatchLine;
        }

        private MyriadHoistAction AlignStop(int n,int j,MyriadHouse home)
        {
            var action=stops[n,j];
            if(home==null || !Navigation.TryNearest(home.Deck,home.Position,6f,out var point))
            {
                if(action)action.gameObject.SetActive(false);
                return null;
            }
            // 两层在远端可能各取了相反一圈。站点绑在本层实体，随所属屋回绕。
            if(!action)stops[n,j]=action=AddRide(home,"down",Vector3.zero,1.68f,n+3*j);
            action.Room=home;
            action.transform.SetParent(home.Root,false);
            action.transform.localPosition=point-home.Position+Vector3.up*.82f;
            action.gameObject.SetActive(true);
            return action;
        }

        private void AlignHoists()
        {
            trackingHoists=-1;
            AlignWestRail();
            for(int n=0;n<3;n++)
            {
                var origin=stops[n,0].Room.Position;
                var hall=AlignStop(n,1,Find(MyriadDeck.Gallery,origin));
                var roof=AlignStop(n,3,hall ? Find(MyriadDeck.Eaves,origin) : null);
                // CA_Interact 只会检索一个最近的宿主，滚轮也只枚举同组的 activeInHierarchy 成员。
                var up=stops[n,2];
                if(hall && roof && !up)
                {
                    var group=NPCInteractionGroupHelper.PrepareGroupedInteractionOwner(hall,"[Myriad]");
                    up=NPCInteractionGroupHelper.AddSubInteractable<MyriadHoistAction>(hall.transform,"Ascend",group,option=>
                    {
                        option.World=this;
                        option.Room=hall.Room;
                        option.Command="up";
                        option.Number=n+6;
                    });
                    if(!up)throw new InvalidOperationException("Myriad gallery hoist "+n);
                    stops[n,2]=up;
                }
                if(up)
                {
                    up.Room=hall ? hall.Room : null;
                    up.gameObject.SetActive(hall && roof);
                }
                DockHoist(n);
            }
        }

        private static Vector3 StopFloor(MyriadHoistAction stop)
        {
            return stop.transform.position-Vector3.up*(stop.Room.Deck==MyriadDeck.Well ? .8f : .82f);
        }

        private void DockHoist(int n)
        {
            var bucket=buckets[n];
            var stop=stops[n,docks[n]];
            if(!stop || !stop.isActiveAndEnabled)
            {
                docks[n]=stops[n,1] && stops[n,1].isActiveAndEnabled ? 1 : 0;
                stop=stops[n,docks[n]];
            }
            bucket.SetParent(stop.Room.Visual,false);
            bucket.localRotation=Quaternion.identity;
            bucket.localPosition=StopFloor(stop)-stop.Room.Position+Vector3.up*.045f;
            bucket.gameObject.SetActive(true);
        }

        // 起鼓后临时沿井底导轨走，不让旧廊屋把空斗横向拖走一间。落锁再绑定新屋实脚点。
        private void TrackHoists()
        {
            if(trackingHoists<0)
            {
                trackingHoists=0;
                for(int n=0;n<3;n++)
                {
                    if(docks[n]==0)continue;
                    var stop=stops[n,docks[n]];
                    var bottom=stops[n,0].Room;
                    if(moving==MyriadDeck.Gallery ? docks[n]!=1 || !held[stop.Room.Id] : !held[bottom.Id])continue;
                    var at=moving==MyriadDeck.Well ? arrive[bottom.Id] : bottom.Position;
                    var next=docks[n]==3 ? Find(MyriadDeck.Eaves,at) : null;
                    if(next==null)
                    {
                        if(moving==MyriadDeck.Gallery)
                        {
                            int x=Mathf.RoundToInt(at.x/MyriadGrid.Pitch)-originAfter.x;
                            int z=Mathf.RoundToInt(at.z/MyriadGrid.Pitch)-originAfter.y;
                            next=Hall(after.RoomAt(x,z));
                        }
                        else next=Find(MyriadDeck.Gallery,at);
                    }
                    // 运动中寻路仍发布上一套位置，只读下一间的局部步点，不等待或重建 A*。
                    var best=36.01f;
                    var local=Vector3.zero;
                    for(int i=0;i<next.Walk.Length;i++)
                    {
                        var p=next.Walk[i];
                        var point=new Vector3(p.x,next.Surface==null?0:next.Surface[i],p.y);
                        if(point.sqrMagnitude>=best)continue;
                        best=point.sqrMagnitude;
                        local=point;
                    }
                    var bucket=buckets[n];
                    bucket.gameObject.SetActive(stop.Room.Visual.gameObject.activeInHierarchy);
                    bucket.SetParent(bottom.Root,false);
                    dockFrom[n]=StopFloor(stop)-stop.Room.Position+
                        Vector3.up*(stop.Room.Position.y-bottom.Position.y+.045f);
                    dockTo[n]=local+Vector3.up*(next.Position.y-bottom.Position.y+.045f);
                    trackingHoists|=1<<n;
                }
            }
            if(trackingHoists==0)return;
            float u=RailPosition((Time.time-began)/MyriadRules.ShiftSeconds);
            for(int n=0;n<3;n++)
                if((trackingHoists&(1<<n))!=0)
                    buckets[n].localPosition=Vector3.Lerp(dockFrom[n],dockTo[n],u);
        }

        internal bool CanRide(MyriadHoistAction site)
        {
            if(!site || !site.isActiveAndEnabled || site.Room==null || site.Room.Deck!=Current ||
                !CanUseSite() || Traveling || TokenBusy || shifting || !Session || !Session.Ready ||
                (CharacterMainControl.Main.transform.position-site.transform.position).sqrMagnitude>7.6f)return false;
            if(site.Command=="rail")return CanBoard(site);
            if(site.Command=="well" && site.Room.Front=="roof10")
            {
                var foot=CharacterMainControl.Main.transform.position;
                return WestLip(site.Room,foot) && WestApproach(foot)!=null;
            }
            if(site.Command=="out")return CanLeaveTower;
            if(site.Command!="up" && site.Command!="down")return true;
            int n=site.Number%3;
            if(n==0 && Current==MyriadDeck.Well && selectedLift!=null)return false;
            var other=stops[n,(site.Number/3)^1];
            if(!other || !other.isActiveAndEnabled || other.Room==null)return false;
            // 到达乘客身边时，两层必须已经在同一圈。不得把远端副本当作升降终点。
            var offset=other.Room.Position-site.Room.Position;
            return offset.x*offset.x+offset.z*offset.z<.01f;
        }

        internal void RideFrom(MyriadHoistAction site)
        {
            if(!CanRide(site))return;
            // A* 有一间远屋等待发布时不闪烁交互提示。提交后再按原位置检查一次。
            if(!Navigation.Ready || TowerMoving){waiting=site; waitLimit=Time.time+.75f;return;}
            switch(site.Command)
            {
                case "rail":BoardRail(site);break;
                case "go":EnterTower();break;
                case "out":LeaveTower();break;
                case "well":
                    if(site.Room.Front=="roof10")JumpWest(site.Room,false);
                    else Fall(site.Room,false);
                    break;
                default:
                    int n=site.Number%3;
                    var other=stops[n,(site.Number/3)^1];
                    var target=StopFloor(other)+Vector3.up*.04f;
                    BeginRide(Ride.Hoist,other.Room.Deck,target);
                    cabin=buckets[n];
                    RigSight(cabin,0f);
                    bool rising=target.y>takeoff.y;
                    Aperture(rising?other.Room:site.Room,rising?target:takeoff,1.88f);
                    cabin.SetParent(Root,true);
                    cabin.position=takeoff;
                    sounds.Play("V05",cabin);
                    sounds.Play(rising ? "W04" : "W05",cabin);
                    break;
            }
        }

        private CharacterMainControl ridePet;
        private ECM2.CharacterMovement petMotor;
        private bool restorePetMotion;

        private void TakePet()
        {
            var pet=LevelManager.Instance ? LevelManager.Instance.PetCharacter : null;
            if(!pet || pet==rider || !pet.gameObject.activeInHierarchy || !pet.Health || pet.Health.IsDead ||
                pet==companion || pet==PetNestCompanionRuntime.CompanionCharacter)return;
            ridePet=pet;
            Tenants.RidePet(pet);
            petMotor=pet.GetComponent<ECM2.CharacterMovement>();
            restorePetMotion=pet.movementControl && pet.movementControl.MovementEnabled;
            if(restorePetMotion)pet.movementControl.MovementEnabled=false;
        }

        private void MoveRider(Vector3 point)
        {
            rider.SetPosition(point);
            if(!ridePet || !ridePet.gameObject.activeInHierarchy)return;
            // 原生跟随在 SetPosition 内把宠物放在手和绳环之间。沿镜头横轴留出两个轮廓。
            var view=GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
            var right=view ? view.transform.right : Vector3.right;
            right.y=0;
            var at=point+right.normalized*.68f+Vector3.up*.045f;
            if(petMotor && petMotor.rigidbody)
                petMotor.SetPositionAndRotation(at,ridePet.transform.rotation,false);
            else ridePet.SetPosition(at);
        }

        // 小半格内最近的路径节点往往就是玩家脚下。先查乘坐时的侧方实板，保留两个身位。
        private bool PetBoard(Vector3 at,out Vector3 safe)
        {
            safe=default;
            if(!Physics.Raycast(at+Vector3.up*.42f,Vector3.down,out var floor,.75f,1<<7,QueryTriggerInteraction.Ignore) ||
                floor.normal.y<.7f)return false;
            var point=floor.point;
            if(Physics.CheckCapsule(point+Vector3.up*.26f,point+Vector3.up*.93f,.25f,
                (1<<6)|(1<<paperLayer),QueryTriggerInteraction.Ignore))return false;
            for(int i=0;i<4;i++)
            {
                var foot=point+(i<2 ? Vector3.right : Vector3.forward)*((i&1)==0 ? .18f : -.18f);
                if(!Physics.Raycast(foot+Vector3.up*.14f,Vector3.down,.28f,1<<7,QueryTriggerInteraction.Ignore))return false;
            }
            safe=point+Vector3.up*.05f;
            return true;
        }

        private void ReleasePet()
        {
            var pet=ridePet;
            ridePet=null;
            petMotor=null;
            if(ReferenceEquals(pet,null))return;
            bool land=pet && !disposed && rider && !ropeCaught && pet.Health && !pet.Health.IsDead &&
                pet.gameObject.activeInHierarchy;
            try
            {
                if(land)
                {
                    var here=rider.transform.position;
                    var side=pet.transform.position-here;
                    side.y=0;
                    if(!PetBoard(here+side,out var safe) && !PetBoard(here-side,out safe) &&
                        (!Navigation.Ready || !TrySupport(here+side*2,2.2f,out safe)))safe=here;
                    pet.SetPosition(safe+Vector3.up*.035f);
                }
            }
            finally
            {
                if(restorePetMotion && pet && pet.movementControl)pet.movementControl.MovementEnabled=true;
                restorePetMotion=false;
                Tenants.RidePet(null);
                if(land)Tenants.Register(pet);
            }
        }

        private void BeginRide(Ride mode,MyriadDeck target,Vector3 end)
        {
            actionCue?.Hide();
            CancelToken();
            rider=CharacterMainControl.Main;
            takeoff=rider.transform.position;
            wasMobile=rider.movementControl.enabled;
            fromDeck=Current;
            toDeck=target;
            arriveAt=end;
            withFriend=mode==Ride.Fall && fromDeck==MyriadDeck.Well && target==MyriadDeck.Eaves && TakeChai();
            rider.movementControl.enabled=false;
            LevelManager.Instance.InputManager.SetMoveInput(Vector2.zero);
            passage=false;
            canCatch=false;
            heavyWarning=false;
            heldInVeil=air=0;
            ride=mode;
            TakePet();
        }

        private bool BeginLoop(Departure area, Vector3 target)
        {
            if(disposed || Traveling || shifting || InCloset || !Navigation.Ready)return false;
            loopArea=area;
            BeginRide(Ride.Loop,MyriadDeck.Gallery,target);
            if(rider)rider.RefreshInteractTarget();
            return true;
        }

        private bool TryLinkedGallery(Departure area)
        {
            if(!Navigation.Ready)return false;
            var pool=new System.Collections.Generic.List<Vector3>(16);
            int skip=area!=null && area.Room!=null && area.Room.Deck==MyriadDeck.Gallery ? area.Room.Id : -1;
            for(int id=0;id<48;++id)
            {
                if(id==skip || id==MyriadGrid.FalseVault || id==MyriadGrid.ExitA ||
                    id==MyriadGrid.ExitB || id==MyriadGrid.LowDoor)continue;
                var room=ById[(int)MyriadDeck.Gallery,id];
                if(room==null || room.Walk==null || room.Walk.Length==0)continue;
                Vector3 hit;
                if(!Navigation.TryNearest(MyriadDeck.Gallery,room.Position,6f,out hit) ||
                    !LandingLinked(hit,true))continue;
                hit.y=Height(MyriadDeck.Gallery)+.04f;
                pool.Add(hit);
            }
            if(pool.Count==0)return false;
            arriveAt=pool[Rng.Next(pool.Count)];
            return true;
        }

        private void EnterTower() { TowerRide(MyriadDeck.Tower,0); }
        private void LeaveTower() { TowerRide(MyriadDeck.Well,CentralHoist); }
        private void TowerRide(MyriadDeck deck,int id)
        {
            if(Traveling || !Navigation.Ready)return;
            var home=ById[(int)deck,id];
            Vector3 goal;
            Vector3 landing=deck==MyriadDeck.Well?new Vector3(TowerCall.x,0,TowerCall.z-.5f):Vector3.back*3;
            if(!Navigation.TryNearest(deck,home.Position+landing,6,out goal))return;
            BeginRide(Ride.Tower,deck,goal+Vector3.up*.035f);
            sounds.Play("V05",rider.transform);
        }

        // 跳井先取下一层的有效落脚点；下方是整块空檐时，遮蔽中切到最近一间实檐的相同局部位置。
        private bool Fall(MyriadHouse home,bool bridge)
        {
            if(Traveling || !Navigation.Ready || Current==MyriadDeck.Tower || home==null)return false;
            var deck=Current==MyriadDeck.Well?MyriadDeck.Eaves:(MyriadDeck)((int)Current+1);
            var start=CharacterMainControl.Main.transform.position;
            var ask=bridge?start:home.Position;
            ask.y=Height(deck);
            Vector3 landing;
            if(!Navigation.TryNearest(deck,ask,6,out landing) || (landing-ask).sqrMagnitude>36.01f)
            {
                if(deck!=MyriadDeck.Eaves)return false;
                float best=float.MaxValue;
                foreach(var roof in Rooms)
                {
                    if(roof.Deck!=deck)continue;
                    var d=(roof.Position-ask).sqrMagnitude;
                    Vector3 hit;
                    if(d>=best || !Navigation.TryNearest(deck,roof.Position,6,out hit))continue;
                    best=d;
                    landing=hit;
                }
                if(best==float.MaxValue)return false;
            }
            BeginRide(Ride.Fall,deck,landing+Vector3.up*.038f);
            // 起跳前 HUD 可能仍缓存井沿的投币项。先让 Traveling 生效，再清一次原生交互目标。
            // 井沿各交互在飞行中已不可用，落地后由原生搜索重新选中。
            if(!bridge)rider.RefreshInteractTarget();
            if(!bridge && home.Deck==MyriadDeck.Eaves)Aperture(home,home.Position,1.42f);
            impulse=bridge?0:5.4f;
            canCatch=!bridge && home.Deck==MyriadDeck.Gallery && home.Id==ropeRoom;
            if(!bridge && (home.Front=="hall36" || home.Front=="hall37"))
            {
                sightWell=home;
                sightWell.RevealInShaft(true);
            }
            if(canCatch)RopeCue();
            shaft=bridge?start:home.Position;
            shaft.y=start.y;
            sounds.Play("V01",rider.transform);
            sounds.Play("V02",rider.transform);
            return true;
        }

        private Vector3 shaft;
        private void CatchLine()
        {
            if(Current==MyriadDeck.Tower && !Traveling && !disposed && Session && Session.Ready &&
                !Duckov.UI.View.ActiveView && TryTowerJump())return;
            if(ride!=Ride.Fall || !canCatch || !rider || !rider.CharacterItem || rider.MaxWeight<=0 ||
                CatchOffset.sqrMagnitude>CatchReach*CatchReach)return;
            actionCue?.Hide();
            if(rider.CharacterItem.TotalWeight>.70f*rider.MaxWeight)
            {
                if(!heavyWarning)Duckov.UI.NotificationText.Push(MyriadLines.Text("EX04.heavy"));
                heavyWarning=true;
                return;
            }
            takeoff=rider.transform.position;
            ride=Ride.Pulled;
            air=0;
            sounds.Stop("V02",rider.transform);
            sounds.Play("V04",knot);
        }

        // 撤离写成以后世界不再走时。黑幕合上前人还攥着绳子，没人托着会掉回井里。
        internal void HoldRope()
        {
            if(ride==Ride.Pulled && rider)MoveRider(takeoff+Vector3.up*11.5f);
        }

        private void TickRide()
        {
            if(!Traveling || !rider)return;
            air+=Time.deltaTime;
            float t=air;
            var cam=GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
            if(ride==Ride.Pulled)
            {
                float up=11.5f*Mathf.SmoothStep(0,1,t/1.8f);
                knot.localPosition=knotRest+Vector3.up*up;
                ReelLine(up,t);
                MoveRider(takeoff+Vector3.up*up);
                if(t<1.8f)return;
                // 绳子到顶就停在那儿，等黑幕合上。放手的话人会从井口掉回去。
                if(!RopeExtract()){MoveRider(shaft+Vector3.back*3.83f);EndRide();}
                return;
            }
            if(ride==Ride.Hoist || ride==Ride.Tower)
            {
                bool tower=ride==Ride.Tower;
                float u=Mathf.Clamp01(t/(tower?2.8f:4.25f));
                if(tower && cam)veil.Show(cam,Mathf.SmoothStep(0,1,(u-.15f)/.23f)*Mathf.SmoothStep(1,0,(u-.62f)/.23f),t);
                // 鼓楼和井底在水平方向未必对齐。沿两根竖直轴运行，只在全遮蔽时对接。
                Vector3 pos;
                if(tower)
                {
                    float sign=Mathf.Sign(arriveAt.y-takeoff.y);
                    pos=u<.5f?takeoff+Vector3.up*(sign*5.4f*Mathf.SmoothStep(0,1,u*2)):
                        arriveAt-Vector3.up*(sign*5.4f*Mathf.SmoothStep(1,0,u*2-1));
                }
                else
                {
                    bool up=arriveAt.y>takeoff.y;
                    float lift=RailPosition((u-.065f)/.87f);
                    pos=Vector3.Lerp(takeoff,arriveAt,lift);
                    float nearTop=up?u:1-u;
                    SetAperture(Mathf.Min((nearTop-.29f)/.135f,(1-nearTop)/.063f));
                    if(cabin)cabin.localRotation=Quaternion.Euler(.41f*Mathf.Sin(t*6)*Mathf.Sin(Mathf.PI*u),0,0);
                }
                if(u>.5f && Current!=toDeck)ChangeFloor(toDeck);
                if(cabin)cabin.position=pos;
                MoveRider(pos);
                if(u<1)return;
                sounds.Play("V06",arriveAt);
                EndRide();
                return;
            }
            bool loopExit=ride==Ride.Loop;
            float gateAt=loopExit?.25f:1.25f;
            if(PreparingLanding && t>=gateAt && (!Navigation.Ready || !LandingLinked(arriveAt,true)))
            {
                // 低帧率时允许异步寻路再走几帧。人物仍在原处，光雾保持完全遮蔽。
                if(heldInVeil<(loopExit?1.5f:2f))
                {
                    // 等待只延长遮蔽，流雾和微尘仍按游戏时间前进。
                    float hold=gateAt-.001f;
                    heldInVeil+=t-hold;
                    air=t=hold;
                }
                else if(!(loopExit?TryLinkedGallery(loopArea):TryLinkedRoof()))
                {
                    // 导航或住户持续占用时回原位，避免悬在遮蔽中或跳进半座桥。
                    Debug.LogWarning((loopExit?"[Myriad] LOOP_LANDING_BLOCKED ":"[Myriad] WELL_LANDING_BLOCKED ")+takeoff+" -> "+arriveAt);
                    MoveRider(takeoff);
                    if(!loopExit)sounds.Stop("V02",rider.transform);
                    EndRide();
                    return;
                }
            }
            if(loopExit)
            {
                float fog=!passage ? Mathf.SmoothStep(0f,1f,t/.25f) : 1f-Mathf.SmoothStep(0f,1f,(t-.25f)/.60f);
                veil.Show(cam,fog,t+heldInVeil);
                if(!passage && t>=.25f)
                {
                    passage=true;
                    if(Current!=MyriadDeck.Gallery)ChangeFloor(MyriadDeck.Gallery);
                    lastWalk=null;
                    MoveRider(arriveAt);
                    Navigation.Bind(MyriadDeck.Gallery,rider);
                    RelocateChai(arriveAt);
                    CompleteLoopLanding(loopArea,Find(MyriadDeck.Gallery,arriveAt));
                }
                if(passage && t>=.85f)EndRide();
                return;
            }
            bool loop=fromDeck==MyriadDeck.Well;
            if(shaftRoom!=null)SetAperture(Mathf.Min(t/.36f,(1.48f-t)/.28f));
            float g=Physics.gravity.y;
            float y=takeoff.y+impulse*t+.5f*g*t*t;
            var p=Vector3.Lerp(takeoff,shaft,Mathf.SmoothStep(0,1,t/.94f));
            if(loop)
            {
                float fog=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.75f,t))*
                    (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.75f,2.1f,t)));
                veil.Show(cam,fog,t+heldInVeil);
                if(t>=1.25f)
                {
                    if(!passage){ChangeFloor(toDeck);passage=true;}
                    y+=Height(toDeck)+29-(takeoff.y+impulse*1.25f+.5f*g*1.25f*1.25f);
                    p=arriveAt;
                }
            }
            else
            {
                float fall=Height(fromDeck)-y;
                if(fall>Storey*.61f && Current!=toDeck)ChangeFloor(toDeck);
                // 井底落脚处可能在井心以外数米。先沿绳圈落到伸手高度，再转向落点，
                // 避免落脚位置挤掉半空的抓绳窗口。普通井与断桥沿用原转向曲线。
                float turnAt=canCatch?CatchHeight-knotRest.y:1.75f;
                p=Vector3.Lerp(p,arriveAt,Mathf.SmoothStep(0,1,(fall-turnAt)/(Storey-turnAt)));
            }
            bool land=(!loop || passage) && impulse+g*t<0 && y<=arriveAt.y;
            p.y=land?arriveAt.y:y;
            MoveRider(p);
            if(withFriend)FallTogether(p,t);
            if(canCatch)RopeCue();
            if(!land)return;
            if(Current!=toDeck)ChangeFloor(toDeck);
            sounds.Stop("V02",rider.transform);
            sounds.Play("V03",arriveAt);
            fx.Play(MyriadFx.Land,rider.transform,arriveAt,Vector3.up,.68f);
            if(loop)WellJumped(withFriend && LandChai(true));
            EndRide();
        }

        // 仅在原目标持续受阻时，在同一片檐上找最近的已接通落脚点。
        private bool TryLinkedRoof()
        {
            if(!Navigation.Ready)return false;
            float best=float.MaxValue;
            var target=shaft;
            target.y=Height(MyriadDeck.Eaves);
            foreach(var room in Rooms)
            {
                if(room.Deck!=MyriadDeck.Eaves)continue;
                float d=(room.Position-target).sqrMagnitude;
                Vector3 hit;
                if(d>=best || d>2*24*24 || !Navigation.TryNearest(room.Deck,room.Position,6,out hit) ||
                    !LandingLinked(hit,true))continue;
                best=d;
                arriveAt=hit+Vector3.up*.038f;
            }
            return best<float.MaxValue;
        }

        private void EndRide()
        {
            actionCue?.Hide();
            if(rider && rider.movementControl)rider.movementControl.enabled=wasMobile;
            if(knot)knot.localPosition=knotRest;
            ReelLine(0,0);
            if(cabin)
            {
                int n=Array.IndexOf(buckets,cabin);
                docks[n]=disposed || toDeck==MyriadDeck.Well ? 0 : toDeck==MyriadDeck.Gallery ? 1 : 3;
                RigSight(cabin,1f);
                DockHoist(n);
                cabin=null;
            }
            SetAperture(0);
            shaftRoom=null;
            sightWell?.RevealInShaft(false);
            sightWell=null;
            veil?.Show(null,0,0);
            loopArea=null;
            ride=Ride.None;
            if(withFriend)LandChai(false);
            withFriend=false;
            ReleasePet();
            rider=null;
        }

        private void DisposeRides()
        {
            waiting=null;
            InputManager.OnInteractButtonDown-=CatchLine;
            if(heldRail!=null)ReleaseRail();
            if(Traveling)EndRide();
            actionCue?.Dispose();
            actionCue=null;
            veil?.Dispose();
            veil=null;
        }
    }

    public sealed class MyriadHoistAction : BossRushBuildingInteractableBase
    {
        internal MyriadWorld World;
        internal MyriadHouse Room;
        internal string Command;
        internal int Number;
        protected override string InteractionGroupLabel { get { return "[Myriad]"; } }
        protected override void Awake()
        {
            base.Awake();
            // 建筑基类会启用 Collider。上行只作为组员，不能再次参与五格原生检索。
            if(Command=="up" && Number>=6 && interactCollider)interactCollider.enabled=false;
        }
        protected override string InteractNameKey { get { return "BossRush_Myriad_ACT."+Command; } }
        protected override string LogPrefix { get { return "[Myriad] "; } }
        protected override bool IsBuildingInteractable() { return World!=null && World.CanRide(this); }
        protected override void OnInteractCompleted() { World?.RideFrom(this); }
    }
}
