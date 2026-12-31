using System;
using System.Collections.Generic;
using BossRush.Utils;
using UnityEngine;
using Object=UnityEngine.Object;
using Post=BossRush.MyriadRoster.Post;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        private readonly Post[] gatePair=new Post[2];
        private float gateReply;
        private bool metPair;
        private readonly int[] lastGateRoom={-1,-1};
        private readonly int[] screens=new int[4];
        private Duel mirrorMaster,puppeteer,cabinet,acrobat;
        private MyriadDrawer drawer;
        private MyriadDrawerAction pull;
        private float drawerPulled,beamDrop;
        private Vector3 drawerStart;
        private static readonly int DrawerId = Shader.PropertyToID("_MyriadDrawer");
        private MyriadHouse drawerHouse;
        private MyriadBeam beam;
        private readonly Transform[] ropes=new Transform[2];
        private readonly Transform[] redKnots=new Transform[2];
        private int looseEnd;
        private Transform hanging;
        private Vector3 restingPosition;
        private Quaternion restingTurn;
        private bool inverted,mirrorHit;
        private int lastSlash=-1;
        // 官方 FireGrenade、ToxGrenade、Injection_Healing、SmokeGrenade，已用 C07Stock 核对。
        private static readonly int[] DrawerItems={941,933,875,660};
        // 四样都值钱，一趟只装六样。拿完照样能抢先拉开打断他，里头是空的。
        private const int DrawerStock=6;
        private int drawersTaken;
        private static readonly string[] DrawerSounds={"B09","B10","B11","B12"};

        private sealed class ImageSet
        {
            internal MyriadMirrors Copies;
            internal readonly float[] Seen=new float[8];
            internal readonly Vector2[] Previous=new Vector2[8];
            internal Transform Group;
            internal readonly Transform[] Receivers=new Transform[8];
            internal void Clear()
            {
                if (Group) { Group.gameObject.SetActive(false); Object.Destroy(Group.gameObject); }
                Copies?.Release();
                Array.Clear(Seen,0,Seen.Length);
                Array.Clear(Previous,0,Previous.Length);
                Array.Clear(Receivers,0,Receivers.Length);
                Group=null;
                Copies=null;
            }
        }
        private readonly ImageSet masterImages=new ImageSet(),playerImages=new ImageSet();
        private sealed class Echo
        {
            internal CharacterMainControl Owner;
            internal MyriadMirrorHit Stroke;
            internal bool Back,CanReturn;
        }
        private readonly Dictionary<Projectile,Echo> echoes=new Dictionary<Projectile,Echo>();
        private Echo currentEcho;

        partial void StartMaster(Duel d)
        {
            Post p=d.Post;
            switch (p.Slot.Chief)
            {
                case MyriadChief.Mirror:
                    mirrorMaster=d;
                    break;
                case MyriadChief.Shadow:
                    puppeteer=d;
                    d.Duty.Take(true);
                    d.Duty.Stop();
                    break;
                case MyriadChief.Drawers:
                    cabinet=d;
                    d.Duty.Take(true);
                    d.Duty.Stop();
                    InstallDrawer(p.Home);
                    break;
                case MyriadChief.Beam:
                    acrobat=d;
                    InstallRopes(p.Home);
                    break;
                case MyriadChief.Gates:
                    gatePair[p.Slot.Member]=p;
                    break;
            }
        }

        private static int RoomOf(Post p,MyriadWorld world)
        {
            if (p==null) return -1;
            var room=p.Actor ? world.StandingRoom(p.Home.Deck,p.Actor.transform) : p.Home;
            return room==null ? -1 : room.Id;
        }

        partial void MasterDown(Post p,DamageInfo info)
        {
            switch (p.Slot.Chief)
            {
                case MyriadChief.Mirror:
                    if (!mirrorHit) Stamp(6);
                    ClearMirrors();
                    mirrorMaster=null;
                    break;
                case MyriadChief.Drawers:
                    ClearDrawer();
                    cabinet=null;
                    break;
                case MyriadChief.Shadow:
                    ClearShadows();
                    puppeteer=null;
                    break;
                case MyriadChief.Beam:
                    ReleaseRopes();
                    acrobat=null;
                    break;
                case MyriadChief.Gates:
                    int i=p.Slot.Member;
                    lastGateRoom[i]=RoomOf(p,this);
                    int other=lastGateRoom[1-i]>=0?lastGateRoom[1-i]:RoomOf(gatePair[1-i],this);
                    Quests?.GuardianFell(i,p.Home.Deck,lastGateRoom[i],gatePair[1-i]?.Home.Deck ?? p.Home.Deck,other);
                    break;
            }
        }

        partial void PauseMasters()
        {
            ClearMirrors();
            ClearShadows();
            if (pull) CloseDrawerFront();
        }
        partial void StopMasters()
        {
            ClearMirrors();
            ClearShadows();
            ReleaseRopes();
            ClearDrawer();
            mirrorMaster=puppeteer=acrobat=cabinet=null;
        }

        private void GateExchange(bool present,MyriadHouse room,Vector3 player)
        {
            Post left=gatePair[0],right=gatePair[1];
            if (right==null || !ActivePost(right)) { gateReply=0; return; }
            var rightRoom=StandingRoom(Current,right.Actor.transform);
            var leftRoom=StandingRoom(Current,left.Actor.transform);
            if (rightRoom==null || leftRoom==null) { gateReply=0; return; }
            if (rightRoom!=leftRoom || InkMark("tenant")=='尸')
            {
                gateReply=0;
                if (metPair && (CombatLine(left,"B06.hurt") || CombatLine(right,"B06.hurt"))) metPair=false;
                return;
            }
            if (!present) { gateReply=0; return; }
            metPair=true;
            if (gateReply>0)
            {
                if (Time.time>gateReply || CombatLine(right,"B06.echo")) gateReply=0;
            }
            else if ((right.Actor.transform.position-player).sqrMagnitude<=18*18 && CombatLine(left,"B06.call"))
                gateReply=Time.time+6f;
        }

        // 影子、抽屉和倒吊都离不开自己那间屋。人站在门外打他，他就隔着门还枪，不追出去，也不干挨。
        // 没人惹他就不开这一枪，路过门口不会平白挨打。
        private void AnswerFromInside(Duel d,Vector3 at,Vector3 player,float height)
        {
            if (Time.time>=d.Riled) return;
            if ((at-player).sqrMagnitude>35*35 || Cover(at,player)) return;
            FireAt(d,player+Vector3.up*height);
        }

        partial void TickMaster(Duel d,MyriadHouse room,Vector3 at,Vector3 player)
        {
            var home=d.Post.Home;
            bool present=home==Find(Current,player) && home==room;
            // 门槛和门外那半座桥也算屋外，抽屉和影子够不着那里。
            var local=player-home.Position;
            bool inside=present && Mathf.Max(Mathf.Abs(local.x),Mathf.Abs(local.z))<9.6f;
            // 血量在 TickChiefs 末尾才记一次，这里比上一拍少就是刚挨了打。
            if (inside) d.Riled=0;
            else if (d.Actor.Health.CurrentHealth<d.LastHealth) d.Riled=Time.time+6f;
            if (d==mirrorMaster)
            {
                RefreshMirrors(present);
                if (masterImages.Group && playerImages.Group) CombatLine(d.Post,"B02.call");
            }
            else if (d==puppeteer) ShadowPlay(d,room,at,player,inside);
            else if (d==cabinet) OpenCabinet(d,room,at,player,inside);
            else if (d==acrobat) Ceiling(d,home,player,inside);
            else if (d.Post.Slot.Chief==MyriadChief.Gates && d.Post.Slot.Member==0)
            {
                // 左门神守住原门，右门神沿官方追击路线出门。桥一收，按两人此刻的脚点判减伤。
                d.Duty.Take(true);
                GateExchange(present,room,player);
                if (room!=home) d.Duty.Go(d.Post.Position,true);
                else
                {
                    d.Duty.Stop();
                    if ((at-player).sqrMagnitude<24*24 && !Cover(at,player)) FireAt(d,player+Vector3.up*1.12f);
                }
            }
        }

        // 井底移排时不走 TickPositions，按同样的在岗、实脚点和楼板条件判定照影房。
        // 原生开火也可能先于本帧的世界更新，不能沿用刚离开的房间。
        private bool InMirrorRoom(Vector3 player)
        {
            if (mirrorMaster==null || Current!=MyriadDeck.Gallery || Traveling || InCloset || QuietPaperGuns ||
                !shotOwner || !shotOwner.Health || shotOwner.Health.IsDead || !ActivePost(mirrorMaster.Post)) return false;
            var home=mirrorMaster.Post.Home;
            if (Find(Current,player)!=home || Tenants.Frozen(home)) return false;
            var at=mirrorMaster.Actor.transform.position;
            return Mathf.Abs(at.y-home.Position.y)<=.9f && Find(Current,at)==home;
        }

        private void RefreshMirrors(bool present)
        {
            if (!present)
            {
                if (masterImages.Group || playerImages.Group || echoes.Count!=0) ClearMirrors();
                return;
            }
            var room=mirrorMaster.Post.Home;
            DrawImages(masterImages,mirrorMaster.Actor,room,true);
            DrawImages(playerImages,shotOwner,room,false);
        }

        private void DrawImages(ImageSet set,CharacterMainControl who,MyriadHouse room,bool hurt)
        {
            if (set.Group && (!who || !who.characterModel || !set.Copies.Matches(who)))set.Clear();
            if (!who || !who.characterModel) return;
            if (!set.Group)
            {
                set.Group=MyriadHouse.Child(room.Visual,hurt?"HouseMirrors":"GuestMirrors");
                set.Copies=new MyriadMirrors(set.Group,who,paper);
                if (hurt)
                    for (int i=0;i<8;i++)
                    {
                        Transform t=MyriadHouse.Child(set.Group,"Image"+i,LayerMask.NameToLayer("DamageReceiver"));
                        t.gameObject.SetActive(false);
                        var hit=t.gameObject.AddComponent<CapsuleCollider>();
                        hit.center=Vector3.up*.83f;
                        hit.radius=.39f;
                        hit.height=1.68f;
                        t.gameObject.AddComponent<DamageReceiver>().health=who.Health;
                        set.Receivers[i]=t;
                    }
            }
            set.Copies.Begin();
            int index=0,drawn=0;
            for (int x=-1;x<=1;x++)
                for (int z=-1;z<=1;z++)
                {
                    if (x==0 && z==0) continue;
                    Vector3 local=who.transform.position-room.Position;
                    local.x=Mathf.Repeat(local.x+9+x*6,18)-9;
                    local.z=Mathf.Repeat(local.z+9+z*6,18)-9;
                    // 槽号随本体移动，跨镜面边界后却已在房间另一头，不能把旧侧的可见时间带过去。
                    // 用屋内坐标区分绕回和整间屋子的搬移。新点仍须在当帧通过正常视野和实体遮挡。
                    var offset=new Vector2(local.x,local.z);
                    var jump=offset-set.Previous[index];
                    if (Mathf.Abs(jump.x)>9 || Mathf.Abs(jump.y)>9) set.Seen[index]=0;
                    set.Previous[index]=offset;
                    Vector3 point=room.Position+local;
                    bool clear=!Physics.CheckCapsule(point+Vector3.up*.35f,point+Vector3.up*1.35f,.31f,1<<6,QueryTriggerInteraction.Ignore);
                    // 每个影子按自己站的地方过视野。真身藏进雾里时，八个影子不会替他露馅，也不会齐刷刷一起没。
                    if (!FOW.FogOfWarWorld.instance || FOW.FogOfWarWorld.TestPointVisibility(point+Vector3.up*.6f)) set.Seen[index]=Time.time+.2f;
                    if (clear && Time.time<set.Seen[index])
                    {
                        set.Copies.Place(point);
                        drawn|=1<<index;
                    }
                    if (hurt) set.Receivers[index].position=point;
                    ++index;
                }
            set.Copies.Bake();
            if (!hurt) return;
            // 合批只保留可见点，受击体仍按八个镜位编号，不能拿合批后的下标认人。
            if (!set.Copies.Drawn) drawn=0;
            for (int i=0;i<8;i++)
            {
                var hit=set.Receivers[i].gameObject;
                bool active=(drawn & (1<<i))!=0;
                if(hit.activeSelf!=active)hit.SetActive(active);
            }
        }
        private void ClearMirrors()
        {
            masterImages.Clear();
            playerImages.Clear();
            currentEcho=null;
            echoes.Clear();
        }
        partial void BeginMirrorShot(Projectile bullet,ref ProjectileContext shot)
        {
            if (echoes.Count!=0) echoes.Remove(bullet);
            if (mirrorMaster==null || !masterImages.Group || !shot.realFromCharacter ||
                shot.realFromCharacter!=mirrorMaster.Actor && shot.realFromCharacter!=shotOwner) return;
            if (!shotOwner || !InMirrorRoom(shotOwner.transform.position))
            {
                ClearMirrors();
                return;
            }
            // 初显前的子弹仍按弹去重，但不能等飞到另一端才补发回身资格。
            var master=masterImages.Copies;
            var guest=playerImages.Copies;
            bool ready=master!=null && guest!=null && master.Presented && guest.Presented && master.Drawn && guest.Drawn &&
                master.Matches(mirrorMaster.Actor) && guest.Matches(shotOwner);
            echoes[bullet]=new Echo { Owner=shot.realFromCharacter, CanReturn=ready };
        }
        partial void EndMirrorShot(Projectile bullet,bool dead,ref float travelled,ref Vector3 start,TrailRenderer trail)
        {
            currentEcho=null;
            Echo echo;
            if (!echoes.TryGetValue(bullet,out echo)) return;
            if (dead || mirrorMaster==null || !echo.Owner)
            {
                echoes.Remove(bullet);
                return;
            }
            if (echo.Back || !echo.CanReturn) return;
            var home=mirrorMaster.Post.Home;
            Vector3 delta=bullet.transform.position-home.Position;
            if (Mathf.Max(Mathf.Abs(delta.x),Mathf.Abs(delta.z))<8.65f) return;
            if (!shotOwner || !InMirrorRoom(shotOwner.transform.position)) { echoes.Remove(bullet); return; }
            MyriadSeamShot trace;
            var min=new MyriadPoint(-8.65f,-8.65f);
            var max=new MyriadPoint(8.65f,8.65f);
            if (!MyriadSeamShot.TryTrace(min,max,FlatPoint(start-home.Position),FlatPoint(bullet.context.direction),out trace) ||
                !echo.Stroke.TryReturn(false)) { echoes.Remove(bullet);return; }
            Vector3 arrival=home.Position+Globe(trace.Return)+Vector3.up*delta.y;
            fx.Seam(home.Root,bullet.transform.position,arrival,true,.36f);
            echo.Back=true;
            bullet.context.team=Teams.all;
            bullet.context.realFromCharacter=null;
            bullet.context.traceTarget=null;
            bullet.context.traceAbility=0;
            travelled=0;
            start=arrival;
            MyriadItemRuntime.MoveAcrossSeam(bullet,trail,arrival);
        }

        internal bool MasterDamage(DamageReceiver receiver,ref DamageInfo info)
        {
            var victim=receiver.health;
            if (disposed || !victim || receiver.IsDead) return true;
            if (stageQuiet!=null && shotOwner && victim==shotOwner.Health) return false;
            if (Current==MyriadDeck.Well && info.fromCharacter==shotOwner && info.damageValue>0 &&
                InkMark("puppet")=='本') InkReturnAlongString(victim,info.damageValue);
            // 墙角、移屋或散弹贴脸时也只闪过实际第七枪的弹丸，不给下一枪或近战无敌帧。
            if (seventhRound && accountant!=null && accountant.Actor && victim==accountant.Actor.Health &&
                info.fromCharacter==shotOwner && info.fromWeaponItemID>0) return false;
            if (mirrorMaster!=null && masterImages.Group)
            {
                if (currentEcho!=null && victim==shotOwner.Health && currentEcho.Owner==shotOwner && currentEcho.Back)
                    mirrorHit=true;
                if (mirrorMaster.Actor && victim==mirrorMaster.Actor.Health)
                {
                    if (currentEcho!=null)
                    {
                        int image=0;
                        // DamageReceiver.Hurt 的前缀先于官方写入 info.toDamageReceiver。
                        for (int i=0;i<8;i++)
                            if (receiver.transform==masterImages.Receivers[i]) { image=i+1;break; }
                        if (!currentEcho.Stroke.Hit(image)) return false;
                    }
                    else if (info.fromCharacter==shotOwner)
                    {
                        if (lastSlash==Time.frameCount) return false;
                        lastSlash=Time.frameCount;
                    }
                }
            }
            if (inverted && acrobat!=null && acrobat.Actor && victim==acrobat.Actor.Health &&
                info.damagePoint.y<acrobat.Post.Home.Position.y+1.8f) return false;
            for (int i=0;i<2;i++)
            {
                var p=gatePair[i]; var other=gatePair[1-i];
                // 保留血量等待复醒的另一人不在场，不能替当前门神挡刀。
                if (p==null || !p.Actor || victim!=p.Actor.Health || other==null || other.Home.Deck!=p.Home.Deck ||
                    !ActivePost(p) || !ActivePost(other)) continue;
                int left=RoomOf(p,this),right=RoomOf(other,this);
                bool unpaired=InkMark("tenant")=='尸';
                if (unpaired && left>=0 && left==right && Time.time>=inkShieldCue)
                {
                    inkShieldCue=Time.time+6;
                    InkCue("tenant","同屋只认一人，双盾散了。","The room counts one guardian. The shields split.");
                }
                info.damageValue=MyriadGatePair.Damage(info.damageValue,left,right,!unpaired);
            }
            return true;
        }

        private void ShadowPlay(Duel d,MyriadHouse room,Vector3 at,Vector3 player,bool present)
        {
            d.Duty.Take(true);
            if (!present) { d.Cancel(this); ClearShadows(); AnswerFromInside(d,at,player,1.05f); return; }
            if (InkMark("shadow")=='白')
            {
                // 收掉尚未落下的掌，也不能让灯重燃时再画出影子。班主仍能亲手还枪。
                if (d.Tell.Pending) d.Cancel(this);
                ClearShadows();
                if (Time.time>=inkShadowCue)
                {
                    inkShadowCue=Time.time+8;
                    InkCue("shadow","四面白幕，影班主改用枪。","The screens go blank. The Shadow Master draws his gun.");
                }
                if (!Cover(at,player)) FireAt(d,player+Vector3.up*1.05f);
                return;
            }
            float offset=Vector3.Distance(at,room.Position);
            for (int i=0;i<4;i++)
            {
                if (!ScreenLit(room,i))
                {
                    if (screens[i]!=0) fx.Cancel(screens[i]);
                    screens[i]=0;
                    continue;
                }
                if (screens[i]!=0) continue;
                var axis=Quaternion.AngleAxis(90*i,Vector3.up)*Vector3.forward;
                screens[i]=fx.Shadow(room.Visual,room.Position+axis*4.71f+Vector3.up*1.23f,-axis,
                    MyriadPuppet.General,1.42f+1.1f/(1+offset),float.PositiveInfinity);
            }
            if (d.Tell.Pending)
            {
                if (!ScreenLit(d.Frame,d.Stage)) { d.Cancel(this); d.Cool=Time.time+1; return; }
                if (ResolveTell(d,player,room.Position+d.Origin))
                {
                    sounds.Play("B07",room.Position+Globe(d.Tell.Strike.Origin));
                    d.Cool=Time.time+2;
                }
                return;
            }
            if (Time.time<d.Cool) return;
            d.Cool=Time.time+.4f;
            for (int i=0;i<4;i++)
            {
                int side=(d.Stage+1+i)&3;
                if (!ScreenLit(room,side)) continue;
                var face=Quaternion.AngleAxis(side*90,Vector3.up)*Vector3.forward;
                var hand=face*4.58f;
                if (Cover(room.Position+hand,player)) continue;
                float dist=Vector3.Distance(at,room.Position+face*5.37f);
                var strike=MyriadStrike.Palm(FlatPoint(player-room.Position),dist);
                if (!Telegraph(d,room,strike,player)) continue;
                d.Stage=side;
                d.Origin=hand;
                CombatLine(d.Post,"B03.call");
                sounds.Play("B06",room.Position+hand);
                break;
            }
        }
        private void ClearShadows()
        {
            for (int i=0;i<4;i++)
            {
                if (screens[i]!=0) fx.Cancel(screens[i]);
                screens[i]=0;
            }
        }

        private void InstallDrawer(MyriadHouse room)
        {
            Sign(MyriadDrawerAction.Key,"ACT.drawer");
            pull=NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadDrawerAction>(
                room.Root,"Drawer",Vector3.zero,site=>
                {
                    site.World=this;
                    var hit=site.GetComponent<SphereCollider>();
                    hit.radius=2.08f;
                    hit.isTrigger=true;
                });
            if (!pull) throw new InvalidOperationException("Myriad drawer action");
            // 正面拉手朝向柜前，抽屉的触发器和实物同用一个屋内坐标。
            var box=MyriadHouse.Child(pull.transform,"MovingDrawer");
            box.localRotation=Quaternion.Euler(0,180,0);
            box.gameObject.AddComponent<MeshFilter>().sharedMesh=Library.MeshFor("drawer");
            box.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Library.Material;
            MyriadFitting.Cover(box,"DrawerHull",true);
            pull.gameObject.SetActive(false);
        }

        private void ClearDrawer()
        {
            inkStored=null;
            CloseDrawerFront();
            if (pull) { pull.World=null;Object.Destroy(pull.gameObject); }
            pull=null;
            drawerPulled=0;
        }
        // 根据模型的 4.64 × 2.515 米柜身投到百斗房 5.1 × 3.15 米的柜体碰撞。
        private static Vector3 DrawerAnchor(int i)
        {
            return new Vector3(-5.6f + (i % 10 - 4.5f) * (.418f * 5.1f / 4.64f),
                (.165f + (i / 10 + .5f) * .222f) * (3.15f / 2.515f), 4.117f);
        }
        private void CloseDrawerFront()
        {
            if (pull && pull.gameObject.activeInHierarchy && drawerHouse != null && !disposed)
                sounds.Play("H13",pull.transform.position);
            if (pull) pull.gameObject.SetActive(false);
            if (drawerHouse == null || !drawerHouse.Interior) return;
            drawerHouse.Interior.GetPropertyBlock(motionBlock);
            motionBlock.SetVector(DrawerId, Vector4.zero);
            drawerHouse.Interior.SetPropertyBlock(motionBlock);
            drawerHouse = null;
        }
        internal bool CanOpenDrawer()
        {
            return !disposed && !shifting && !InkBlankDrawer && cabinet!=null && pull && pull.gameObject.activeInHierarchy &&
                Current==MyriadDeck.Gallery && cabinet.Tell.Pending && Time.time<cabinet.Started+drawer.Tell.Delay;
        }
        internal void ClaimDrawer()
        {
            if (!CanOpenDrawer()) return;
            var copy=drawer;
            if (!copy.Open(drawer.Index,true,Time.time)) return;
            int kind=(int)drawer.Tell.Move-(int)MyriadMove.Fire;
            bool stocked=drawersTaken<DrawerStock;
            if (stocked)
            {
                if (!GrantDoseOrMeal(DrawerItems[kind],shotOwner)) return;
                ++drawersTaken;
            }
            drawer=copy;
            inkStored=null;
            drawerStart=pull.transform.localPosition;
            drawerPulled=Time.time;
            cabinet.Cancel(this);
            cabinet.Cool=Time.time+2.5f;
            CombatLine(cabinet.Post,stocked ? "B04.hurt" : "B04.empty");
            Quests?.DrawerClaimed(drawer.Index,true);
        }
        private void OpenCabinet(Duel d,MyriadHouse room,Vector3 at,Vector3 player,bool present)
        {
            d.Duty.Take(true);
            if (!present)
            {
                d.Cancel(this);
                if (pull.gameObject.activeSelf) CloseDrawerFront();
                AnswerFromInside(d,at,player,1.05f);
                return;
            }
            if (drawerPulled>0)
            {
                float u=Mathf.Clamp01((Time.time-drawerPulled)/.46f);
                float reach=u<.46f?Mathf.SmoothStep(0,1,u/.46f):1-Mathf.SmoothStep(0,1,(u-.46f)/.54f);
                pull.transform.localPosition=Vector3.Lerp(d.Origin,drawerStart+Vector3.back*.29f,reach)+
                    (drawerStart-d.Origin)*Mathf.Clamp01(1-u/.46f);
                if (u>=1) { drawerPulled=0;CloseDrawerFront(); }
                return;
            }
            if (d.Tell.Pending)
            {
                float age=Time.time-d.Started;
                Vector3 pos=d.Origin+Vector3.back*(.27f*Mathf.SmoothStep(0,1,Mathf.Clamp01(age/.27f)));
                pull.transform.localPosition=pos;
                if (!drawer.Open(drawer.Index,false,Time.time)) return;
                CloseDrawerFront();
                if (ResolveInkDrawer(d,room,player)) return;
                int kind=(int)drawer.Tell.Move-(int)MyriadMove.Fire;
                CombatLine(d.Post,"B04.call");
                sounds.Play(DrawerSounds[kind],pull.transform.position);
                ResolveTell(d,player,room.Position+new Vector3(pos.x,0,pos.z));
                d.Cool=Time.time+2;
                return;
            }
            if (Time.time<d.Cool) return;
            d.Cool=Time.time+.33f;
            int index=Rng.Next(100);
            var hatch=DrawerAnchor(index);
            var opening=new Vector3(hatch.x,0,3.5f);
            if (Cover(room.Position+opening,player)) return;
            var delta=player-room.Position;
            var contents=(MyriadMove)((int)MyriadMove.Fire+(d.Stage&3));
            var aim=contents==MyriadMove.Needles?opening:delta;
            var candidate=new MyriadDrawer(index,contents,FlatPoint(aim),FlatPoint(delta-opening),Time.time);
            // 出屉时锁字。两张预告须共用一处能走到的安全点，收桥打断后另选。
            char mark=InkMark("drawer");
            if (!Telegraph(d,room,candidate.Tell,player,mark=='自' ? null : inkStored)) return;
            ArmInkDrawer(d,room,mark);
            ++d.Stage;
            d.Origin=hatch;
            drawer=candidate;
            drawerHouse = room;
            room.Interior.GetPropertyBlock(motionBlock);
            motionBlock.SetVector(DrawerId, new Vector4(hatch.x,hatch.y,hatch.z,1));
            room.Interior.SetPropertyBlock(motionBlock);
            pull.transform.localPosition=hatch;
            pull.gameObject.SetActive(true);
            sounds.Play("B08",pull.transform.position);
        }

        private void InstallRopes(MyriadHouse room)
        {
            for (int i=0;i<2;i++)
            {
                var t=ropes[i]=MyriadHouse.Child(room.Root,"LampCord"+i);
                t.localPosition=new Vector3(i==0?-2.664f:2.664f,3.32f,0);
                // 铜提梁属于家具，只有可打断的红结单独转动。父级不跟着停用的伤害盒消失。
                var cord=redKnots[i]=MechanismMesh(room.Visual,"cord_grip");
                cord.localPosition=t.localPosition-Vector3.up*.363f;
                var sensor=t.gameObject.AddComponent<BoxCollider>();
                sensor.size=new Vector3(.24f,.86f,.24f);
                sensor.enabled=false;
                MoonwatchSceneryHit.Attach(sensor,CutCord);
            }
            hanging=MyriadHouse.Child(room.Root,"Rafter",LayerMask.NameToLayer("DamageReceiver"));
            var hit=hanging.gameObject.AddComponent<CapsuleCollider>();
            hit.radius=.42f;
            hit.height=1.78f;
            hanging.gameObject.AddComponent<DamageReceiver>().health=acrobat.Actor.Health;
            hanging.gameObject.SetActive(false);
        }
        private void CutCord(DamageInfo hit)
        {
            if (disposed || acrobat==null || !acrobat.Actor || hit.fromCharacter!=shotOwner || !beam.CutRope(Time.time)) return;
            CombatLine(acrobat.Post,"B05.hurt");
            beamDrop=Time.time;
            looseEnd=(hit.damagePoint-ropes[0].position).sqrMagnitude<=(hit.damagePoint-ropes[1].position).sqrMagnitude?0:1;
            Pose(acrobat.Actor,MyriadPose.Stumble,1.3f);
            acrobat.Duty.Stop();
            acrobat.Duty.Take(true);
            acrobat.Duty.Lock(true);
            foreach (var line in ropes) if (line) line.gameObject.SetActive(false);
        }
        private void Invert(bool on)
        {
            if (on==inverted || acrobat==null || !acrobat.Actor || !acrobat.Actor.characterModel) return;
            var model=acrobat.Actor.characterModel.transform;
            if (on)
            {
                restingPosition=model.localPosition;
                restingTurn=model.localRotation;
            }
            model.localPosition=restingPosition+(on?Vector3.up*3.69f:Vector3.zero);
            model.localRotation=on?Quaternion.Euler(0,0,180)*restingTurn:restingTurn;
            hanging.gameObject.SetActive(on);
            foreach (var line in ropes) if (line) line.gameObject.SetActive(on);
            if (on)
                foreach (var cord in redKnots) if (cord) cord.localRotation=Quaternion.identity;
            inverted=on;
        }
        // 灯和倒挂的桌椅下方是正常走道。单独检验天花板上的直线路径，不改变地面的寻路。
        internal bool ClearRafter(MyriadHouse home,Vector3 from,Vector3 to)
        {
            from-=home.Position;
            to-=home.Position;
            from.y=to.y=0;
            var delta=to-from;
            var length=delta.magnitude;
            var path=new Ray(from,delta);
            foreach (var shape in Library.Get(home.Key).Shapes)
            {
                float low=shape.Center.y-shape.Size.y*.5f;
                if (shape.Kind!=0 || low<1.94f || low>3.64f) continue;
                var center=shape.Center;
                center.y=0;
                var box=new Bounds(center,shape.Size+new Vector3(1.52f,0,1.52f));
                if (box.Contains(from) || box.Contains(to)) return false;
                float hit;
                if (length>.001f && box.IntersectRay(path,out hit) && hit<=length) return false;
            }
            return true;
        }
        // 走到一半被叫停，人可能正卡在倒挂的桌椅底下。从那里看去处处走不通，不先挪出来就再也不动了。
        private bool NearestGap(MyriadHouse home,Vector3 from,out Vector3 gap)
        {
            float best=float.PositiveInfinity;
            gap=from;
            foreach (var v in home.Walk)
            {
                if (Mathf.Abs(v.x)>8.5f || Mathf.Abs(v.y)>8.5f) continue;
                var point=home.Position+new Vector3(v.x,0,v.y);
                float far=(point-from).sqrMagnitude;
                if (far>=best || !ClearRafter(home,point,point)) continue;
                best=far;
                gap=point;
            }
            return best<float.PositiveInfinity;
        }

        private void Ceiling(Duel d,MyriadHouse home,Vector3 player,bool present)
        {
            d.Duty.Take(true);
            if (beam.Grounded(Time.time))
            {
                if (inverted && d.Actor.characterModel)
                {
                    float u=Mathf.Clamp01((Time.time-beamDrop)/.62f);
                    var tail=redKnots[looseEnd];
                    if (tail)
                    {
                        float fall=Mathf.SmoothStep(0,1,u*1.85f);
                        float sway=Mathf.Sin(u*14f)*27f*u*(1-u);
                        tail.localRotation=Quaternion.Euler((looseEnd==0?-1:1)*(81f*fall+sway),0,0);
                    }
                    var model=d.Actor.characterModel.transform;
                    model.localPosition=restingPosition+Vector3.up*(3.69f*(1-u*u));
                    model.localRotation=Quaternion.Euler(0,0,180*(1-Mathf.SmoothStep(0,1,u)))*restingTurn;
                    hanging.position=d.Actor.transform.position+Vector3.up*(.83f+2.03f*(1-u*u));
                    if (u>=1)
                    {
                        Invert(false);
                        fx.Play(MyriadFx.Land,d.Post.Home.Root,d.Actor.transform.position,Vector3.down,.53f);
                    }
                }
                return;
            }
            d.Duty.Lock(false);
            Invert(true);
            hanging.position=d.Actor.transform.position+Vector3.up*2.86f;
            if (!present) { d.Duty.Stop(); AnswerFromInside(d,d.Actor.transform.position,player,.83f); return; }
            CombatLine(d.Post,"B05.call");
            if (Time.time>=d.Follow)
            {
                d.Follow=Time.time+2;
                var from=d.Actor.transform.position;
                Vector3 gap;
                if (!ClearRafter(home,from,from) && NearestGap(home,from,out gap)) d.Duty.Go(gap,false);
                else for (int i=0;i<home.Walk.Length;i++)
                {
                    var v=home.Walk[(d.Stage++)%home.Walk.Length];
                    if (Mathf.Abs(v.x)>8.5f || Mathf.Abs(v.y)>8.5f) continue;
                    var destination=home.Position+new Vector3(v.x,0,v.y);
                    if ((destination-from).sqrMagnitude<4f || !ClearRafter(home,from,destination)) continue;
                    d.Duty.Go(destination,false);
                    break;
                }
            }
            if (!Cover(d.Actor.transform.position,player)) FireAt(d,player+Vector3.up*.83f);
        }
        private void ReleaseRopes()
        {
            Invert(false);
            if (hanging) Object.Destroy(hanging.gameObject);
            foreach (var line in ropes) if (line) Object.Destroy(line.gameObject);
            foreach (var tail in redKnots) if (tail) Object.Destroy(tail.gameObject);
            inverted=false;
        }
    }

    public sealed class MyriadDrawerAction : BossRushBuildingInteractableBase
    {
        internal const string Key="BossRush_Myriad_ACT.drawer";
        internal MyriadWorld World;
        protected override string InteractNameKey { get { return Key; } }
        protected override string LogPrefix { get { return "[Myriad] "; } }
        protected override bool IsBuildingInteractable() { return World!=null && World.CanOpenDrawer(); }
        protected override void OnInteractCompleted() { World?.ClaimDrawer(); }
    }
}
