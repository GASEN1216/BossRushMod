using System;
using Duckov.Utilities;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        private Transform breakingSeal, retiredCup, retiredSeat, chips, splinters, malletProp;
        private int breachSide;
        private bool keeperTea, relieved;
        private float teaBegan, nextFinish, retryVictory;
        private const float FarewellTime = 7.55f;
        internal bool WholeFarewell
        {
            get
            {
                float age = Time.time - wholeBorn;
                return wholeDefeated && !wholeFinished && !SaidBy(age,FarewellTime,15f);
            }
        }

        // 末枪和告别这十几秒是三个人的戏。旁人先停手，玩家也不会被流弹带走。
        private System.Collections.Generic.List<BossAIController> stageQuiet;

        private void BeginStageQuiet()
        {
            if (stageQuiet!=null || Enemies==null || Current!=FightDeck || Traveling || InCloset) return;
            PauseChiefs();
            stageQuiet=new System.Collections.Generic.List<BossAIController>(16);
            foreach (var post in Enemies.Posts)
            {
                if (!ActivePost(post)) continue;
                var hold=new BossAIController(post.Actor,"Myriad");
                stageQuiet.Add(hold);
                hold.Pause();
            }
        }

        private bool HoldStage()
        {
            if (stageQuiet==null) return false;
            if (WholeUnmasked && !wholeFinished && (intercept || wholeDefeated) && Current==FightDeck && !Traveling &&
                !InCloset && shotOwner && shotOwner.Health && !shotOwner.Health.IsDead) return true;
            EndStageQuiet();
            return false;
        }

        private void EndStageQuiet()
        {
            var held=stageQuiet;
            if (held==null) return;
            stageQuiet=null;
            foreach (var hold in held)
            {
                hold.Resume();
                hold.Cleanup();
            }
        }

        private void SaveWholeVictory()
        {
            if (Story.Ending == 2 || Time.time < retryVictory) return;
            retryVictory = Time.time + 1f;
            if (!CommitWholeVictory()) Debug.LogWarning("[Myriad] K04_B save pending");
        }
        private Vector3 teaKeeperSeat = new Vector3(-4,0,6);
        private Vector3 teaTray, teaFacing;
        private const float BreakDelay=.84f;

        private static readonly int BreachFocus=Shader.PropertyToID("_MyriadBreach");
        private MaterialPropertyBlock breachBlock;
        private Vector4 breachLast;
        private bool breachActive;
        private Light breachGlow;
        private Transform breachRig;
        private Transform[] brokenBoards;
        private float brokenAt;

        private void AimBreach(Vector4 sight)
        {
            if ((breachLast-sight).sqrMagnitude<.000009f) return;
            var frame=LowHome.Windows;
            if (!frame) return;
            if (breachBlock==null) breachBlock=new MaterialPropertyBlock();
            frame.GetPropertyBlock(breachBlock);
            breachBlock.SetVector(BreachFocus,sight);
            frame.SetPropertyBlock(breachBlock);
            breachLast=sight;
        }

        private void CloseBreach()
        {
            AimBreach(Vector4.zero);
            DestroyStagePart(ref breachRig);
            brokenBoards=null;
            breachGlow=null;
            breachActive=false;
        }

        private void RefreshBreach()
        {
            if (wholeDefeated || whole==null || !whole.Actor || wholeFinished || !shotOwner)
            {
                CloseBreach();
                return;
            }
            var room=LowHome;
            bool active=Current==MyriadDeck.Gallery && FightDeck==Current && !Traveling && !InCloset;
            var actor=whole.Actor.transform.position;
            var d=actor-room.Position;
            float reach=Mathf.Max(Mathf.Abs(d.x),Mathf.Abs(d.z));
            float age=wholeDrawn ? Time.time-brokenAt : -1;
            float width=wholeDrawn ? Mathf.Lerp(1.82f,1.16f,Mathf.Clamp01(age/.83f)) : 1.7f;
            width*=Mathf.SmoothStep(0,1,(14.18f-reach)/1.7f);
            AimBreach(active && Mathf.Abs(d.y)<2.3f && width>.01f
                ? new Vector4(actor.x,actor.y+.87f,actor.z,width) : Vector4.zero);
            if (!breachRig) return;
            if (age>=.92f)
            {
                DestroyStagePart(ref breachRig);
                brokenBoards=null;
                breachGlow=null;
                return;
            }
            if (breachRig.gameObject.activeSelf!=active) breachRig.gameObject.SetActive(active);
            if (!active) return;
            if (age<0)
            {
                breachGlow.intensity=Mathf.Lerp(1.08f,2.27f,Mathf.Clamp01((Time.time-wholeBorn)/BreakDelay));
                return;
            }
            breachGlow.color=Color.Lerp(new Color(1f,.39f,.126f),new Color(.94f,.11f,.039f),age*2.7f);
            breachGlow.intensity=2.45f*(1-Mathf.SmoothStep(0,1,age/.92f));
            if (brokenBoards==null) return;
            for (int j=0;j<brokenBoards.Length;++j)
            {
                int i=j/2;
                float side=(j&1)==0 ? -1 : 1;
                float duration=.538f+i*.064f+(j%2)*.043f;
                float u=Mathf.Clamp01(age/duration);
                float lift=(1-u)*(.77f+i*.27f)+4.905f*duration*duration*u*(1-u);
                float fade=1-Mathf.SmoothStep(0f,1f,(age-duration)/.18f);
                var board=brokenBoards[j];
                board.localPosition=new Vector3(side*(.18f+i*.47f+u*(1.2f-i*.29f)),.098f+lift,
                    (.108f+u*(1.45f-i*.29f))*(Story.ReducedMotion?.58f:1));
                float turn=Story.ReducedMotion ? 0 : 28*Mathf.Sin(Mathf.PI*u);
                board.localRotation=Quaternion.Euler(-87*u,side*(15+i*22+turn),side*(i*13+turn));
                board.localScale=new Vector3(fade,fade*(1-i*.19f),fade);
            }
        }

        private static Vector3 DoorAxis(int side) { return Quaternion.Euler(0,90f*side,0)*Vector3.forward; }

        private bool PickBreach(MyriadHouse room,out Vector3 point)
        {
            // 只从既有的通门冲出。取玩家这一侧，出门后的桥和墙仍由原有门位管理。
            Vector3 relative=shotOwner.transform.position-room.Position;
            float score=float.NegativeInfinity;
            breachSide=-1;
            point=default;
            for (int i=0;i<4;i++)
            {
                if ((room.Doors&(1<<i))==0) continue;
                Vector3 axis=DoorAxis(i);
                float s=Vector3.Dot(relative,axis);
                Vector3 spot;
                if (s<=score || !StandWhole(room,axis*8.5f,out spot)) continue;
                score=s;
                point=spot;
                breachSide=i;
            }
            return breachSide>=0;
        }

        private void BreakBoards()
        {
            brokenAt=Time.time;
            if (!breachRig) return;
            brokenBoards=new Transform[6];
            // 同一扇门断成六束。木心断茬和铜门钉贴着门板走，只在画面中飞出，不挡弹也不推人。
            var board=Utensil(breachRig,"SplitDoor",Vector3.zero,g=>
            {
                g.Rail(0,0,0,.28f,.793f,.069f,0x84402A);
                g.Rail(-.019f,.007f,.041f,.228f,.77f,.021f,0x9B3020,26);
                g.Rail(0,-.21f,0,.328f,.101f,.142f,0x583C31,1);
                for (int s=-1;s<=1;s+=2)
                {
                    g.Rail(0,-.21f,.084f*s,.067f,.067f,.04f,0xD69B4B,1,0,45);
                    g.Rail(-s*.103f,s*.435f,0,.062f,.225f,.051f,0xDA995C,3,0,s*6);
                    g.Rail(s*.073f,s*.388f,0,.058f,.166f,.053f,0xD1743F,3,0,s*9);
                }
            });
            brokenBoards[0]=board;
            var timber=board.GetComponent<MeshFilter>().sharedMesh;
            for (int i=1;i<brokenBoards.Length;++i)
                brokenBoards[i]=Plume(breachRig,"SplitDoor",timber,Library.Material);
            RefreshBreach();
        }

        private void BeginBreach()
        {
            wholeBorn=Time.time;
            lastInput=wholeBorn;
            wholeSpeakAt=wholeBorn+3.5f;
            MapPauseUntil(Mathf.Max(pausedUntil,wholeBorn+2.5f));
            var room=LowHome;
            var face=DoorAxis(breachSide);
            var pivot=face*9.8f+Vector3.up*1.4f;
            var width=2f*room.LaneHalf;
            var shape=breachSide%2==0?new Vector3(width,3f,.36f):new Vector3(.36f,3f,width);
            // 人已经站到门槛上时直接演破门，不能把正在通行的玩家、守卫或宠物关进木板。
            bool clear=true;
            foreach (var hit in Physics.OverlapBox(room.Position+pivot,shape*.5f+new Vector3(.36f,0,.36f),
                Quaternion.identity,~0,QueryTriggerInteraction.Collide))
            {
                if (hit && (hit.GetComponentInParent<CharacterMainControl>() || hit.GetComponentInParent<AICharacterController>()))
                { clear=false; break; }
            }
            if (clear && (room.Doors&(1<<breachSide))!=0)
            {
                breakingSeal=Plume(room.Visual,"LastPanel",room.ShutterFor(1<<breachSide),Library.Material);
                breakingSeal.gameObject.layer=6;
                var solid=breakingSeal.gameObject.AddComponent<BoxCollider>();
                solid.center=pivot;
                solid.size=shape;
            }
            breachRig=MyriadHouse.Child(room.Visual,"RivenThreshold");
            breachRig.localPosition=face*9.8f;
            var toward=Vector3.Dot(shotOwner.transform.position-room.Position,face)>9.8f ? face : -face;
            breachRig.localRotation=Quaternion.LookRotation(toward);
            var wick=MyriadHouse.Child(breachRig,"Vermilion");
            wick.localPosition=new Vector3(.34f,1.48f,.72f);
            breachGlow=wick.gameObject.AddComponent<Light>();
            breachGlow.type=LightType.Point;
            breachGlow.range=5.31f;
            breachGlow.color=new Color(1f,.067f,.026f);
            breachGlow.shadows=LightShadows.None;
            breachActive=true;
            RefreshBreach();
            whole.Actor.SetAimPoint(shotOwner.transform.position+Vector3.up);
            Pose(whole.Actor,MyriadPose.Brace,BreakDelay);
            sounds.Play("P10",room.Position+pivot);
            SetWholeMusic(true);
            chiefCard?.Show(MyriadLines.Text("M4B.boss_name"),MyriadIllustrations.Room(40),Story.ReducedMotion);
            Debug.Log("[Myriad] K04_BREACH side="+breachSide+" seal="+clear+" team="+whole.Actor.Team+
                " weapon="+(whole.Actor.CurrentHoldItemAgent ? whole.Actor.CurrentHoldItemAgent.Item.TypeID : 0));
        }

        private bool StepBreach()
        {
            if (wholeDrawn) return false;
            var face=DoorAxis(breachSide);
            if (Time.time<wholeBorn+BreakDelay)
            {
                if (breakingSeal && (LowHome.Doors&(1<<breachSide))!=0)
                {
                    float push=Mathf.Clamp01((Time.time-wholeBorn)/BreakDelay);
                    breakingSeal.localPosition=face*(.038f*push*Mathf.Sin(push*24f));
                }
                return true;
            }
            wholeDrawn=true;
            DestroyStagePart(ref breakingSeal);
            var at=LowHome.Position+face*9.8f;
            sounds.Play("P11",at);
            BreakBoards();
            var across=Vector3.Cross(Vector3.up,face);
            fx.Play(MyriadFx.Joint,LowHome.Root,at+Vector3.up*1.11f+across*.79f,face,.74f);
            fx.Play(MyriadFx.Joint,LowHome.Root,at+Vector3.up*.58f-across*.76f,face,.68f);
            whole.Actor.Health.SetInvincible(false);
            whole.Cool=Time.time+1.35f;
            whole.Duty.Go(shotOwner.transform.position,true);
            battleCalls.Hold(Time.time);
            Narrate("M4B.boss_open");
            return true;
        }

        // 只有这一把复制枪真正打中掌鼓人的受击体才算挡枪。官方无敌只拦扣血，
        // Projectile 仍会将实际命中的 DamageReceiver 交回该枪，不能用预计飞行时间冒充命中。
        private ItemSetting_Gun finalGun;
        private CharacterMainControl finalShooter;
        private float nextFinalTry;
        private int finalShots;
        private bool finalCaught, finalArmed, reserveTried;
        private Collider ownerBody, keeperBody;
        private Collider[] keeperReceivers;
        private float guardHeld, nextFinalStep, stepUntil, unseenFor;
        private MyriadHouse shotStepRoom;
        private Vector3 shotStep;

        private void ResetFinalLine()
        {
            ownerBody=keeperBody=null;
            keeperReceivers=null;
            shotStepRoom=null;
            guardHeld=nextFinalStep=stepUntil=unseenFor=0;
        }

        private void ReadGuardBodies(CharacterMainControl friend)
        {
            keeperBody=friend.mainDamageReceiver.GetComponent<Collider>();
            keeperReceivers=friend.GetComponentsInChildren<Collider>(true);
            for (int i=0;i<keeperReceivers.Length;i++)
            {
                var receiver=keeperReceivers[i].GetComponent<DamageReceiver>();
                if (!receiver || receiver.health!=friend.Health) keeperReceivers[i]=null;
            }
        }

        // 末枪必须朝玩家来。由枪口到玩家受击体中心的有限射线判断能否由掌鼓人接下。
        private bool GuardInLine(Vector3 muzzle,Vector3 goal,Vector3 from,out Vector3 impact)
        {
            impact=default;
            var line=goal-muzzle;
            float span=line.magnitude;
            if (!keeperBody || !keeperBody.enabled || span<2.5f) return false;
            line/=span;
            float depth=Vector3.Dot(from+Vector3.up*.83f-muzzle,line);
            if (depth<1.72f || depth>span-.68f) return false;
            RaycastHit hit;
            var ray=new Ray(muzzle,line);
            if (!keeperBody.Raycast(ray,out hit,span) || hit.distance<1.32f) return false;
            // 挡枪动作前倾时，翅尖或头部也可能抢在胸口之前碰弹，按最靠近枪口的受击体留距离。
            foreach (var box in keeperReceivers)
            {
                if (!box || box==keeperBody || !box.enabled || !box.gameObject.activeInHierarchy) continue;
                if (box.Raycast(ray,out var other,hit.distance) && other.distance<hit.distance) hit=other;
            }
            if (hit.distance<1.32f) return false;
            impact=hit.point;
            return !Physics.Linecast(muzzle,impact,GameplayDataSettings.Layers.blockBulletLayers,QueryTriggerInteraction.Ignore);
        }

        // 尽量让两个人留在玩家的原机位内。镜头只用于挑站位，不参与命中或切换玩家视角。
        private static bool FinalInView(Vector3 foot)
        {
            var camera=GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
            // 第一人称一扭头就框不住两个人，站位只看走不走得到、打不打得着。
            if (!camera || MyriadView.EyeLevel(camera)) return true;
            var head=foot+Vector3.up*1.12f;
            var point=camera.WorldToViewportPoint(head);
            return point.z>0 && point.x>.055f && point.x<.945f && point.y>.09f && point.y<.905f &&
                !Physics.Raycast(head,(camera.transform.position-head).normalized,4.45f,1<<6,QueryTriggerInteraction.Ignore);
        }

        private bool FindGuard(Vector3 muzzle,Vector3 aim,float y,out Vector3 guard)
        {
            var line=aim-muzzle;
            float span=line.magnitude;
            guard=default;
            if (span<3.05f) return false;
            line/=span;
            for (int i=0;i<4;i++)
            {
                float range=i==0 ? Mathf.Min(2.48f,span-.91f) : i==1 ? 3.06f : i==2 ? 2.10f : 3.68f;
                if (range>span-.85f) continue;
                var step=muzzle+line*range;
                step.y=y;
                if (!ClearWhole(Find(FightDeck,step),step) || WholeCover(whole.Actor.transform.position,step)) continue;
                guard=step;
                return true;
            }
            return false;
        }

        // 镜头能框住脚点不代表玩家能看到。只读原版当帧的视角、夜视和遮挡结果，
        // 不改 Hider、角色阵营或玩家朝向。换层后还需等观察者重新认出实际的身体。
        private static bool FinalSight(Vector3 foot)
        {
            return FinalInView(foot) && (!FOW.FogOfWarWorld.instance ||
                FOW.FogOfWarWorld.TestPointVisibility(foot+Vector3.up*.85f));
        }

        // 靠墙或走廊迎面相遇时，从玩家实际观察方向向两侧找合法的射位。
        // 紧贴拐角时仍给原有四米下限留出余量，跨过遮挡则直接走现有寻路。
        private bool StepForFinal(Vector3 at,Vector3 player,Vector3 axis,float age)
        {
            if (age>=nextFinalStep)
            {
                nextFinalStep=age+.86f;
                shotStepRoom=null;
                stepUntil=0;
                float best=float.PositiveInfinity;
                var look=shotOwner.GetCurrentAimPoint()-player;
                look.y=0;
                look=look.sqrMagnitude>.001f ? look.normalized : -axis;
                // 近圈避开窄门、桌角，外圈给真身和持槌同伴留下各自的脚点。
                for (int i=0;i<24;i++)
                {
                    float angle=((i+1)/2)*((i&1)==1 ? 15f : -15f);
                    var dir=Quaternion.Euler(0,angle,0)*look;
                    for (int ring=0;ring<3;ring++)
                    {
                        var step=player+dir*(ring==0 ? 4.32f : ring==1 ? 4.86f : 5.84f);
                        float score=(step-at).sqrMagnitude;
                        if (score<.16f || score>=best || !FinalSight(step)) continue;
                        var room=Find(FightDeck,step);
                        if (!ClearWhole(room,step) || WholeCover(step,player)) continue;
                        var guard=Vector3.Lerp(step,player,.59f);
                        if (!FinalInView(guard) || !ClearWhole(Find(FightDeck,guard),guard)) continue;
                        if (WholeCover(at,step)) score+=36f;
                        // 别在视锥边缘反复露头又消失。
                        score+=Mathf.Abs(angle)*.19f;
                        if (score>=best) continue;
                        best=score;
                        shotStepRoom=room;
                        shotStep=step-room.Position;
                        stepUntil=age+.83f;
                    }
                }
            }
            if (age>=stepUntil || shotStepRoom==null || shotStepRoom.Deck!=FightDeck) return false;
            var to=shotStepRoom.Position+shotStep;
            if ((to-at).sqrMagnitude<.14f) return false;
            whole.Duty.Go(to,true,.18f);
            partner.Duty.Go(Vector3.Lerp(to,player,.59f),true,.18f);
            return true;
        }

        private void RetryIntercept()
        {
            // 退路被堵时交还战斗控制。保留 1 点生命，下一次致命伤重新走实际挡枪，不结算剧情。
            UnwatchFinal();
            whole.Release();
            partner.Duty.Stop();
            intercept=false;
            wholeHealth.SetInvincible(false);
            whole.Cool=Time.time+.85f;
            // 挡枪前已举起的槌不能在交还控制的第一帧打掉最后一点血、又立刻锁进演出。
            slamDue=0;
            slamNext=Mathf.Max(slamNext,Time.time+2.6f);
            EndStageQuiet();
            Debug.LogWarning("[Myriad] K04_REPOSITION shots="+finalShots+" age="+interceptTime+" unseen="+unseenFor);
        }

        private void UnwatchFinal()
        {
            if (finalGun) finalGun.onHurtEnemyEvent?.RemoveListener(CaughtRound);
            if (finalShooter) finalShooter.OnShootEvent-=SentRound;
            finalGun=null;
            finalShooter=null;
            finalArmed=false;
        }

        private void SentRound(DuckovItemAgent source)
        {
            if (finalArmed && source is ItemAgent_Gun gun && gun.GunItemSetting==finalGun)
            {
                ++finalShots;
                nextFinalTry=Time.time+.58f;
            }
        }

        private void CaughtRound(DamageReceiver receiver,DamageInfo hit)
        {
            if (!finalArmed || lastImpact>0 || disposed || !receiver || !finalShooter ||
                hit.fromCharacter!=finalShooter || partner==null || !partner.Actor ||
                receiver.health!=partner.Actor.Health) return;
            finalCaught=true;
            lastImpact=Time.time;
            var actor=partner.Actor;
            var house=Find(FightDeck,actor.transform.position);
            sounds.Play("P10",actor.transform.position);
            fx.Play(MyriadFx.Joint,house.Root,hit.damagePoint,hit.damageNormal,.52f);
            Debug.Log("[Myriad] K04_CAUGHT weapon="+hit.fromWeaponItemID+" at="+hit.damagePoint);
        }

        private ItemAgent_Gun LastWeapon(CharacterMainControl actor)
        {
            var gun=actor.GetGun();
            // 近战出击时沿用敌人预设原配的枪，仍走持枪、装填和扣弹。
            if (!gun && !finalShooter)
            {
                var original=actor.PrimWeaponSlot()?.Content;
                if (original && original.GetComponent<ItemSetting_Gun>())
                    gun=actor.agentHolder.ChangeHoldItem(original) as ItemAgent_Gun;
            }
            if (!gun || !gun.GunItemSetting) return null;
            var setting=gun.GunItemSetting;
            if (setting!=finalGun)
            {
                UnwatchFinal();
                finalShooter=actor;
                finalGun=setting;
                finalShooter.OnShootEvent+=SentRound;
                if (setting.onHurtEnemyEvent==null)
                    setting.onHurtEnemyEvent=new UnityEngine.Events.UnityEvent<DamageReceiver,DamageInfo>();
                setting.onHurtEnemyEvent.AddListener(CaughtRound);
                if (gun.BulletCount==0)
                {
                    int round=BorrowCaliber(gun.Item,setting,setting);
                    if (round>0)
                    {
                        setting.SetTargetBulletType(round);
                        SkyIslandEnemyArmory.TopUpReserve(actor.CharacterItem,setting,round,WholeName);
                    }
                }
            }
            if (!gun.IsReloading() && gun.BulletCount==0 && Time.time>=nextFinalTry)
            {
                actor.TryToReload();
                nextFinalTry=Time.time+.32f;
            }
            return gun;
        }

        private void LastShot()
        {
            BeginStageQuiet();
            // 异层、挪排、暂停寻路时不消耗同伴赶到的时间。
            interceptTime+=Time.deltaTime;
            float age=interceptTime;
            var enemy=whole.Actor;
            var friend=partner.Actor;
            var at=enemy.transform.position;
            var from=friend.transform.position;
            if (lastImpact<=0)
            {
                var gun=LastWeapon(enemy);
                if (!reserveTried && (age>1.2f && (!gun || !gun.muzzle) ||
                    age>4.3f && gun && gun.BulletCount==0 && !gun.IsReloading()))
                {
                    reserveTried=true;
                    UnwatchFinal();
                    SkyIslandEnemyArmory.Arm(enemy,SkyIslandEnemyTier.Chief);
                    gun=LastWeapon(enemy);
                }
                if (age>=13f || (finalShots>=5 && Time.time>=nextFinalTry)) { RetryIntercept(); return; }
                if (!ownerBody && shotOwner.mainDamageReceiver)
                    ownerBody=shotOwner.mainDamageReceiver.GetComponent<Collider>();
                if (!keeperBody && friend.mainDamageReceiver)
                    ReadGuardBodies(friend);
                var aim=ownerBody ? ownerBody.bounds.center : shotOwner.transform.position+Vector3.up*.83f;
                var towards=aim-at;
                towards.y=0;
                float distance=towards.magnitude;
                var axis=distance>.01f?towards/distance:Vector3.forward;
                enemy.SetAimPoint(aim);
                var muzzle=gun && gun.muzzle ? gun.muzzle.position : at+Vector3.up*.83f;
                var player=shotOwner.transform.position;
                Vector3 guard=default;
                bool route=distance>=4f && distance<=12f && !WholeCover(at,player) &&
                    FindGuard(muzzle,aim,from.y,out guard);
                bool frame=route && FinalSight(at) && FinalInView(guard);
                bool visible=frame && !enemy.Hidden;
                if (!visible)
                {
                    guardHeld=0;
                    unseenFor+=Time.deltaTime;
                    if (frame && unseenFor<.32f)
                    {
                        whole.Duty.Stop();
                        partner.Duty.Stop();
                        return;
                    }
                    if (distance<=12f && StepForFinal(at,player,axis,age)) return;
                    if (distance>12f || !route && distance>4f || WholeCover(at,player))
                    {
                        whole.Duty.Go(player,true,.19f);
                        partner.Duty.Go(at,true,.21f);
                    }
                    else { whole.Duty.Stop(); partner.Duty.Stop(); }
                    return;
                }
                unseenFor=0;
                shotStepRoom=null;
                stepUntil=nextFinalStep=0;
                whole.Duty.Stop();
                enemy.SetRunInput(false);
                Vector3 impact;
                if (!FinalInView(from) || !GuardInLine(muzzle,aim,from,out impact))
                {
                    guardHeld=0;
                    partner.Duty.Go(guard,true,.14f);
                    // 最后一小步比行为树的停车半径更短，让角色自己迈到射线上。
                    var drift=guard-from;
                    if (drift.sqrMagnitude<1.2f && drift.sqrMagnitude>.0025f && !WholeCover(from,guard))
                    {
                        partner.Duty.Stop();
                        friend.SetRunInput(false);
                        friend.SetMoveInput(Vector3.ClampMagnitude(drift*3f,1f));
                    }
                    return;
                }
                partner.Duty.Stop();
                friend.SetRunInput(false);
                friend.SetAimPoint(at+Vector3.up*.8f);
                Pose(friend,MyriadPose.Brace,.31f);
                guardHeld+=Time.deltaTime;
                if (guardHeld>=.19f && age>=.97f && Time.time>=nextFinalTry && gun && gun.muzzle &&
                    gun.BulletCount>0 && !gun.IsReloading())
                {
                    finalArmed=true;
                    guardHeld=0;
                    nextFinalTry=Time.time+.35f;
                    enemy.Trigger(true,true,false);
                    whole.Triggered=true;
                }
                return;
            }
            whole.Duty.Stop();
            UnwatchFinal();
            partner.Duty.Stop();
            if (Time.time-lastImpact<.37f) return;
            Pose(friend,MyriadPose.Double,.69f);
            wholeHealth.SetInvincible(false);
            wholeHealth.Hurt(new DamageInfo(shotOwner){damageType=DamageTypes.realDamage,
                damageValue=Mathf.Max(wholeHealth.CurrentHealth+1f,2f),damagePoint=at+Vector3.up*.82f,damageNormal=Vector3.up});
            if (wholeDefeated)
                fx.Play(MyriadFx.Crash,Find(FightDeck,at).Root,at,Vector3.up,.93f);
        }

        private void RevealShavings()
        {
            if (relieved) return;
            relieved=true;
            if (partner==null || !partner.Actor || impactHouse==null) return;
            var actor=partner.Actor;
            var home=impactHouse.Visual;
            var floor=impactLocal;
            floor.y=.016f;
            // 碎屑贴着这块地板走，木胎、卷起的漆皮和露白的断面使用同一套屋材。
            chips=Utensil(home,"LacquerShavings",floor,g=>
            {
                for (int i=0;i<49;i++)
                {
                    float a=2.39996f*i;
                    float r=.061f+.941f*Mathf.Pow((i+1)/49f,1.48f);
                    float x=Mathf.Cos(a)*r,z=Mathf.Sin(a)*r*.87f;
                    float y=.038f+.169f*(1-r)*(1-r);
                    float width=(.216f+.049f*(i%5))*(1-.49f*r);
                    g.Shaving(x,y,z,a*57.2958f+19*(i%4),width,.067f+i%4*.023f,
                        i%3==0?0xE4AC6A:0xB77340,i%4==0?0x9B251C:0xD4381D);
                }
            });
            splinters=Utensil(home,"DriftingLacquer",floor,g=>
            {
                for (int i=0;i<23;i++)
                {
                    float a=i*2.4f;
                    float r=.18f+.123f*(i%5);
                    g.Rail(Mathf.Cos(a)*r,.093f*(i%6),Mathf.Sin(a)*r,.083f+i%5*.029f,.026f,
                        .051f,i%3==0?0xE3AF6C:0xD6321B,26,i*23,i*37);
                }
            });
            var cinder=MyriadHouse.Child(splinters,"LastEmber");
            cinder.localPosition=Vector3.up*.67f;
            var light=cinder.gameObject.AddComponent<Light>();
            light.type=LightType.Point;
            light.color=new Color(1,.42f,.165f);
            light.range=2.84f;
            light.intensity=1.04f;
            light.shadows=LightShadows.None;
            sounds.Play("P10",actor.transform.position);
            fx.Play(MyriadFx.Joint,home,actor.transform.position+Vector3.up*.72f,Vector3.up,.86f);
            ShowFighter(partner,false);
        }

        private void EndWhole(bool here)
        {
            float age=Time.time-wholeBorn;
            SaveWholeVictory();
            if (partner!=null && partner.Actor && !relieved)
            {
                ShowFighter(partner,here);
                if (here)
                {
                    partner.Duty.Take(true);
                    partner.Duty.Stop();
                    partner.Actor.SetAimPoint(shotOwner.transform.position+Vector3.up*.85f);
                }
            }
            if (age>=2.45f && nextFinish==0)
            {
                Narrate("M4B.keeper_end");
                nextFinish=wholeBorn+FarewellTime;
                if (partner!=null && partner.Actor)
                {
                    var model=partner.Actor.characterModel;
                    var face=model?model.CustomFace:null;
                    var eyes=face && face.eyePart!=null ? face.eyePart.PartInstance : null;
                    var bill=face && face.mouthPart!=null ? face.mouthPart.PartInstance : null;
                    if (eyes) eyes.transform.localScale=Vector3.Scale(eyes.transform.localScale,new Vector3(1f,.38f,1f));
                    if (bill) bill.transform.localRotation*=Quaternion.Euler(-9,0,0);
                    Pose(partner.Actor,MyriadPose.Drop,1.31f);
                }
            }
            if (age>=5.45f) RevealShavings();
            if (splinters)
            {
                float u=Mathf.Clamp01((age-5.45f)/.92f);
                splinters.localPosition=chips.localPosition+Vector3.up*(1.08f*(1-u*u));
                float turn=Story.ReducedMotion?24f:89f;
                splinters.localRotation=Quaternion.Euler(0,u*turn,0);
                splinters.localScale=Vector3.one*(.48f+.52f*Mathf.Sin(u*2.63f));
                if (u>=1) DestroyStagePart(ref splinters);
            }
            // 他的话念完再收场，英文句子长也不会断在半截。
            if (nextFinish<=0 || !SaidBy(age,FarewellTime,15f) || Story.Ending!=2) return;
            RevealNote(2,"N15.title");
            wholeFinished=true;
            if (wholeHealth)
            {
                wholeHealth.OnHealthChange.RemoveListener(WholeLife);
                wholeHealth.OnDeadEvent.RemoveListener(WholeDown);
            }
            wholeHealth=null;
            RemoveFighter(partner);
            partner=null;
            RemoveFighter(whole);
            whole=null;
            Debug.Log("[Myriad] K04_END_B shavings="+(chips!=null));
        }

        internal void BeginKeeperRetirement()
        {
            if (disposed || Story.Ending!=4 || keeperTea) return;
            if (!towerRetired) RetireTower(true);
            // 这一趟亲手放倒过他，就只滚来一根鼓槌。茶室那张凳子下回再坐。
            keeperTea=!keeperDown;
            wholeRetry=0;
            if (!takingOver) return;
            // 只有这次交接落槌。回访的掌鼓人已经坐在茶室，不在门口再掉一件。
            try { LeaveMallet(LowHome.Position+retirementFoot); }
            catch (Exception ex) { Debug.LogWarning("[Myriad] K04 retirement mallet "+ex); }
        }

        private void LeaveMallet(Vector3 feet)
        {
            var room=Find(MyriadDeck.Gallery,feet);
            if (room==null || malletProp) return;
            var into=room.Position-feet;
            into.y=0;
            into=into.sqrMagnitude>.12f?into.normalized:Vector3.forward;
            var landing=feet;
            for (int i=0; i<8; ++i)
            {
                var point=feet+Quaternion.Euler(0,45f*i+24f,0)*into*1.02f;
                if (ClearWhole(room,point)) { landing=point; break; }
            }
            var graphic=Object.Instantiate(MyriadEquipmentModels.Prefab("MyriadFinalBeat"),room.Visual,false);
            malletProp=graphic.transform;
            malletProp.name="RetiredKeeperMallet";
            var local=landing-room.Position;
            local.y=.115f;
            malletProp.localPosition=local;
            malletProp.localRotation=Quaternion.Euler(-12,Vector3.SignedAngle(Vector3.forward,into,Vector3.up)+40,90);
            malletProp.localScale=Vector3.one*1.8f;
            graphic.SetActive(true);
            fx.Toss(room.Root,malletProp,landing+into*.53f+Vector3.up*1.18f);
        }

        private void TickKeeperTea(Vector3 player)
        {
            var room=Hall(19);
            bool here=Current==MyriadDeck.Gallery && !Traveling && (room.Position-player).sqrMagnitude<38*38;
            if (partner==null)
            {
                if (here && !shifting && Navigation.Ready && Time.time>=wholeRetry)
                    IssuePair(true).Forget();
                return;
            }
            ShowFighter(partner,here);
            if (!here || !partner.Actor || !retiredCup || shifting || Tenants.Frozen(room)) return;
            var actor=partner.Actor;
            partner.Duty.Take(true);
            partner.Duty.Lock(true);
            if ((actor.transform.position-room.Position-teaKeeperSeat).sqrMagnitude>.16f)
            {
                if (!ClearWhole(room,room.Position+teaKeeperSeat)) return;
                actor.SetPosition(room.Position+teaKeeperSeat);
                Tenants.Register(actor);
            }
            actor.SetAimPoint(actor.transform.position+teaFacing*2+Vector3.up*.7f);
            Pose(actor,MyriadPose.Tea,.22f);
            float phase=Mathf.Repeat(Time.time-teaBegan,6.2f);
            float cup=Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Min(phase,2.6f-phase)*1.33f));
            retiredCup.position=Vector3.Lerp(room.Position+teaTray,
                actor.transform.position+teaFacing*.346f+Vector3.up*.863f,cup);
            retiredCup.rotation=Quaternion.AngleAxis(-24*cup,Vector3.Cross(Vector3.up,teaFacing));
        }

        private void SitKeeper()
        {
            var room=Hall(19);
            teaBegan=Time.time;
            // 两态石桌桌缘 z=4.75 上表面 1.117。低凳与人物都随屋移动，不随临时避让点偏移。
            teaFacing=Vector3.back;
            teaTray=new Vector3(-4,1.117f,4.68f);
            retiredSeat=Utensil(room.Visual,"KeeperStool",teaKeeperSeat,g=>
            {
                g.Round(0,.026f,0,.293f,0,.053f,0x482326,10);
                g.Round(0,.161f,0,.171f,0,.224f,0x602F27,10);
                g.Round(0,.257f,0,.214f,0,.032f,0x986332,10);
                g.Round(0,.312f,0,.317f,0,.079f,0x432725,12);
                g.Round(0,.361f,0,.289f,0,.027f,0x813321,12);
            });
            partner.Actor.SetTeam(Teams.middle);
            partner.Actor.Health.SetInvincible(true);
            partner.Duty.Lock(true);
            retiredCup=Utensil(room.Visual,"KeeperCeladon",teaTray,g=>
            {
                g.Round(0,0,0,.071f,0,.026f,0x729683,12);
                g.Round(0,.068f,0,.102f,.076f,.118f,0xACC8AC,12);
                g.Round(0,.119f,0,.104f,.077f,.009f,0xD9AB6D,6);
                g.Round(0,.11f,0,.076f,0,.008f,0x803E1D,12);
            });
            Debug.Log("[Myriad] K04_TEA actor="+partner.Actor.GetInstanceID()+" seat="+teaKeeperSeat);
        }

        private static void DestroyStagePart(ref Transform part)
        {
            if (part) { part.gameObject.SetActive(false); Object.Destroy(part.gameObject); }
            part=null;
        }

        private void StopWholeStage()
        {
            EndStageQuiet();
            CloseBreach();
            DestroyStagePart(ref breakingSeal);
            DestroyStagePart(ref retiredCup);
            DestroyStagePart(ref retiredSeat);
            DestroyStagePart(ref chips);
            DestroyStagePart(ref splinters);
            DestroyStagePart(ref malletProp);
            UnwatchFinal();
            finalShots=0;
            finalCaught=reserveTried=false;
            ResetFinalLine();
            nextFinalTry=0;
            keeperTea=relieved=false;
            nextFinish=retryVictory=0;
            impactHouse=null;
        }
    }

    internal sealed partial class MyriadJoinery
    {
        // 每片露一段未上漆的木胎，背部收成斜茬，漆皮从厚端翘起。共用屋材和单张网格。
        internal void Shaving(float x,float y,float z,float yaw,float length,float width,int wood,int red)
        {
            var q=Quaternion.Euler(0,yaw,0);
            var c=new Vector3(x,y,z);
            var a=q*Vector3.right*(length*.5f);
            var b=q*Vector3.forward*(width*.5f);
            var p=c-a-b;
            var l=c-a+b;
            var r=c+a+b*.16f;
            var t=c+.61f*a-.57f*b;
            var d=Vector3.down*.036f;
            var grain=Dye(wood,3);
            Face(p,l,r,t,grain);
            Face(t+d,r+d,l+d,p+d,grain);
            Face(p,p+d,l+d,l,grain);
            Face(l,l+d,r+d,r,grain);
            Face(r,r+d,t+d,t,grain);
            Face(t,t+d,p+d,p,grain);
            var rise=Vector3.up*(width*.51f);
            var lip=Vector3.up*.004f;
            var lacquer=Dye(red,26);
            var u=c+.19f*a-.63f*b+lip;
            var v=c+.26f*a+.54f*b+lip;
            Face(p+lip,l+lip,v,u,lacquer);
            Face(u,v,r+rise,t+rise,lacquer);
        }
    }
}
