using System;
using System.Collections.Generic;
using HarmonyLib;
using ItemStatsSystem;
using UnityEngine;
using Post=BossRush.MyriadRoster.Post;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        private readonly MyriadCalls battleCalls=new MyriadCalls();

        internal bool CombatLine(Post p,string key)
        {
            float now=Time.time;
            if (!battleCalls.MaySpeak(now,key) || disposed || !Session || !Session.Ready || !shotOwner ||
                shifting || Traveling || InCloset || TokenBusy || heardSite>=0 || checkChat>now+.55f ||
                (Current!=MyriadDeck.Tower && SoundingBeat) || p==null || p.Home.Deck!=Current ||
                p.Slot.Post==MyriadPost.Puppet || !ActivePost(p) ||
                (p.Actor.transform.position-shotOwner.transform.position).sqrMagnitude>18*18 ||
                BossRushUI.IsOfficialHudHidden() || BossRushUI.IsGamePaused()) return false;
            var line=MyriadLines.Pair(key);
            CallOut(line[0],line[1]);
            battleCalls.Spoke(now,key);
            return true;
        }

        internal void NoticePost(Post p)
        {
            if (!shotOwner || !p.AI || p.Slot.Post==MyriadPost.Puppet || p.Slot.Post==MyriadPost.Named ||
                p.Slot.Post==MyriadPost.Turf) return;
            bool tracking=p.AI.searchedEnemy && p.AI.searchedEnemy==shotOwner.mainDamageReceiver;
            // 自己没开枪，也可能正被人追着打。惊吓一律等这阵过去。
            if (tracking) lastCombat=Time.time;
            if (tracking==p.Tracking) return;
            p.Tracking=tracking;
            if (!tracking)
            {
                if (!p.AI.searchedEnemy && p.AI.enabled) CombatLine(p,"CALL.lost");
                return;
            }
            switch (p.Slot.Post)
            {
                case MyriadPost.Guard:
                case MyriadPost.Artisan:
                    if (!CombatLine(p,p.Slot.Post==MyriadPost.Guard?"CALL.Guard":"CALL.Artisan") &&
                        Find(Current,p.Actor.transform.position)==Find(Current,shotOwner.transform.position))
                        CombatLine(p,"CALL.alarm");
                    break;
                case MyriadPost.Ranger: CombatLine(p,"CALL.Ranger"); break;
                case MyriadPost.Escort: CombatLine(p,"CALL.Escort"); break;
                case MyriadPost.Drummer: CombatLine(p,"CALL.Drummer"); break;
            }
        }

        private void DousedLamp(int id)
        {
            int cell=id>>2;
            if (Enemies==null || cell/48!=(int)Current) return;
            var home=ById[(int)Current,cell%48];
            if (home==null) return;
            if (puppeteer!=null && puppeteer.Post.Home==home && ActivePost(puppeteer.Post))
            {
                CombatLine(puppeteer.Post,"B03.hurt");
                return;
            }
            foreach (var p in Enemies.Posts)
                if ((p.Slot.Post==MyriadPost.Marksman || p.Slot.Post==MyriadPost.Guard) &&
                    p.Home.Deck==Current && ActivePost(p) && Find(Current,p.Actor.transform.position)==home &&
                    CombatLine(p,"CALL.dark")) return;
        }

        private void HurtLine(Duel d)
        {
            switch (d.Post.Slot.Chief)
            {
                case MyriadChief.Mirror: CombatLine(d.Post,"B02.hurt"); break;
                case MyriadChief.Lanterns: CombatLine(d.Post,"B08.hurt"); break;
                case MyriadChief.Abacus: CombatLine(d.Post,"B09.hurt"); break;
                case MyriadChief.BackGunner: CombatLine(d.Post,"B10.hurt"); break;
                case MyriadChief.InkLine: CombatLine(d.Post,"B11.hurt"); break;
                case MyriadChief.Strings: CombatLine(d.Post,"B12.hurt"); break;
            }
        }

        private sealed class Duel
        {
            internal readonly Duty Duty;
            internal Post Post { get { return Duty.Post; } }
            internal CharacterMainControl Actor { get { return Post.Actor; } }
            internal MyriadHouse Frame;
            internal MyriadTell Tell;
            internal MyriadFxInk Ink;
            internal bool Triggered, Ready, Music;
            internal float Started, Cool, Follow, Avoid, LastHealth, Riled;
            internal int FX,Stage;
            internal Vector3 Axis,Origin,Entry,Exit;
            internal MyriadNightWatch Night;
            internal MyriadAbacus Counter;
            internal int SecondTell;
            internal Duel(Duty duty) { Duty=duty; LastHealth=Actor.Health.CurrentHealth; }
            internal void Release()
            {
                if (Triggered && Actor) Actor.Trigger(false,false,true);
                Triggered=false;
            }
            internal void Cancel(MyriadWorld owner)
            {
                Release();
                if (FX!=0) owner.fx.Cancel(FX);
                FX=0;
                if (SecondTell!=0) { owner.fx.Cancel(SecondTell); SecondTell=0; }
                if (Ink!=null) { Ink.Dispose(); Ink=null; }
                Ready=false;
                Tell.Cancel();
            }
        }

        private readonly Dictionary<int,Duel> duels=new Dictionary<int,Duel>(17);
        private readonly Dictionary<Projectile,Duel> backs=new Dictionary<Projectile,Duel>();
        private CharacterMainControl shotOwner;
        private Duel accountant,gunner;
        private long shotNo;
        private readonly List<Projectile> pellets=new List<Projectile>(12);
        private readonly Dictionary<Projectile,bool> numbered=new Dictionary<Projectile,bool>(32);
        private bool ordinaryRound,seventhRound;
        internal void MovingRound(Projectile projectile)
        {
            currentEcho=null;
            if (echoes.Count>0) echoes.TryGetValue(projectile,out currentEcho);
            // 官方死亡回调先于 OnHurt，上一发的命中不代表致死原因。
            bool seventh=false;
            bool counted=accountant!=null && numbered.TryGetValue(projectile,out seventh);
            ordinaryRound=counted && !seventh;
            seventhRound=counted && seventh;
        }
        private static string Theme(MyriadChief chief)
        {
            switch (chief)
            {
                case MyriadChief.Drum:return "M1";
                case MyriadChief.Mirror:return "M2a";
                case MyriadChief.Shadow:return "M2b";
                case MyriadChief.Drawers:return "M2c";
                case MyriadChief.Beam:return "M2d";
                case MyriadChief.Gates:return "M2e";
                default:return null;
            }
        }

        partial void PrepareChiefs()
        {
            chiefCard=new ChiefCard();
            shotOwner=CharacterMainControl.Main;
            if (shotOwner) shotOwner.OnShootEvent+=CountShot;
            ReconcileTower();
            if (Story.Ending==4) BeginKeeperRetirement();
        }
        partial void StartChief(Duty d)
        {
            var p=d.Post;
            if (p.Slot.Post!=MyriadPost.Named && p.Slot.Post!=MyriadPost.Drummer) return;
            var duel=new Duel(d);
            duels.Add(p.Slot.Id,duel);
            switch (p.Slot.Chief)
            {
                case MyriadChief.Abacus:
                    accountant=duel;
                    break;
                case MyriadChief.BackGunner: gunner=duel; d.Take(true); d.Stop(); break;
                case MyriadChief.NightWatch:
                case MyriadChief.Strings: d.Take(true); d.Stop(); break;
                default: StartMaster(duel); StartTowerActor(duel);break;
            }
        }
        partial void StopChiefs()
        {
            StopWhole();
            HideEntrance();
            chiefCard?.Dispose();
            chiefCard=null;
            announced=0;
            if (shotOwner)
            {
                shotOwner.OnShootEvent-=CountShot;
                // 穿板时退场也要还原移动开关。随后清空玩家引用，避免收板时再把人送回鼓楼。
                if (plunge && shotOwner.movementControl)
                    shotOwner.movementControl.MovementEnabled=oldMove;
            }
            foreach (var d in duels.Values)
            {
                d.Cancel(this);
                if (d.Music) sounds.Boss(Theme(d.Post.Slot.Chief),d.Actor,false);
            }
            shotOwner=null;
            ordinaryRound=seventhRound=false;
            numbered.Clear();
            pellets.Clear();
            accountant=gunner=null;
            backs.Clear();
            inkRounds.Clear();
            duels.Clear();
            StopMasters();
            StopTower();
        }
        partial void PauseChiefs()
        {
            PauseWhole();
            HideEntrance();
            foreach (var d in duels.Values)
            {
                d.Cancel(this);
                d.Cool=Time.time+1;
            }
            backs.Clear();
            PauseMasters();
        }
        partial void TickChiefs(Vector3 player)
        {
            ReconcileTower();
            TickEntrance();
            TickWhole(player);
            foreach (var d in duels.Values)
            {
                bool active=Current==d.Post.Home.Deck && ActivePost(d.Post);
                if (!active && (d.Ready || d.Tell.Pending || d.Triggered)) d.Cancel(this);
                float health=active?d.Actor.Health.CurrentHealth:0f;
                if (health>0 && health<d.LastHealth) HurtLine(d);
                d.LastHealth=health;
                var theme=Theme(d.Post.Slot.Chief);
                if (theme==null) continue;
                bool master=d.Post.Slot.Chief==MyriadChief.Drum;
                bool nearby=active && (d.Actor.transform.position-player).sqrMagnitude<23*23;
                if (master) nearby=active && !Traveling && !deadDrum &&
                    (Story.Rested ? foe : nearby || HoldingKeeper);
                bool firstBeat=nearby && NameChief(d);
                if (nearby==d.Music) continue;
                d.Music=nearby;
                sounds.Boss(theme,d.Actor,nearby);
                // M1 自带第一拍。这里仅驱动实体鼓面，不能再叠一声 B01。
                if (firstBeat) StrikeGreatDrum(false);
            }
            TickTower(player);
        }

        partial void TickChief(Duty duty,MyriadHouse home,Vector3 at,Vector3 player,int seen)
        {
            Duel d;
            if (!duels.TryGetValue(duty.Post.Slot.Id,out d)) return;
            d.Release();
            switch (d.Post.Slot.Chief)
            {
                case MyriadChief.NightWatch: NightPatrol(d,home,at,player); break;
                case MyriadChief.Lanterns:
                    if (Current==MyriadDeck.Gallery) PushLights(duty,home,player,true);
                    break;
                case MyriadChief.InkLine:
                    if (Current==MyriadDeck.Well) InkCut(d,home,at,player);
                    break;
                case MyriadChief.Strings:
                    duty.Take(true);
                    duty.Stop();
                    if (d.Actor.Health.CurrentHealth<d.LastHealth) d.Riled=Time.time+6f;
                    // 线断以后他只能自己开枪。手电照得到的地方直接打，再远就要先惹到他。
                    if (MyriadStrings.Shoots(seen) || StringsCut && (at-player).sqrMagnitude<MyriadSight.Torch*MyriadSight.Torch)
                    {
                        if (!Cover(at,player)) FireAt(d,player+Vector3.up*1.05f);
                    }
                    else if (StringsCut) AnswerFromInside(d,at,player,1.05f);
                    break;
                case MyriadChief.BackGunner: BackGun(d,at,player);break;
                case MyriadChief.Abacus:
                    if (Time.time>=d.Avoid && duty.Locked) duty.Lock(false);
                    break;
                default: TickMaster(d,home,at,player);break;
            }
        }

        // 三个木头人全倒了，手里没有线可牵，他只能自己开枪。
        private bool StringsCut
        {
            get
            {
                foreach (var p in Enemies.Posts)
                    if (p.Slot.Follows==MyriadChief.Strings && !p.Dead) return false;
                return true;
            }
        }

        private static readonly int[] ChiefPrizes={
            0,BossRushItemIds.MyriadFinalBeat,BossRushItemIds.MyriadSwapDrum,BossRushItemIds.MyriadPaperCoat,
            BossRushItemIds.MyriadHundredDrawers,BossRushItemIds.MyriadLanternReel,BossRushItemIds.MyriadStuddedHelm,
            BossRushItemIds.MyriadEaveBell,BossRushItemIds.MyriadDeadweight,BossRushItemIds.MyriadSeventhBead,
            BossRushItemIds.MyriadRoundAgain,BossRushItemIds.MyriadInkLine,BossRushItemIds.MyriadWoodenFace
        };
        private static bool Reward(Post p,int item)
        {
            bool success=item>0 && MyriadRoster.Give(p,item);
            if (!success) Debug.LogWarning("[Myriad] could not add prize "+item+" to "+p.Slot.Id);
            return success;
        }

        partial void ChiefDown(Post p,DamageInfo info)
        {
            var chief=p.Slot.Chief;
            if (chief==MyriadChief.None) return;
            Duel d;
            if (duels.TryGetValue(p.Slot.Id,out d))
            {
                if (d.Music) sounds.Boss(Theme(chief),p.Actor,false);
                d.Cancel(this);
                duels.Remove(p.Slot.Id);
            }
            if (d==gunner) { gunner=null; backs.Clear(); }
            if (d!=null && d==accountant)
            {
                if (ordinaryRound && info.fromCharacter==shotOwner && info.fromWeaponItemID>0) Stamp(10);
                numbered.Clear();
                pellets.Clear();
                accountant=null;
            }
            MasterDown(p,info);
            if (chief==MyriadChief.Drawers) UnlockStore();
            if (chief==MyriadChief.Drum) TowerVictory();
            if (chief==MyriadChief.Gates)
                foreach (var other in Enemies.Posts)
                    if (other!=p && other.Slot.Chief==chief && !other.Dead) return;

            // 两个身体只结算一次。楼主沿用 MoonwatchVisits.Award，交付成功后才清空累计次数。
            Reward(p,BossRushItemIds.MyriadDrumToken);
            if (chief==MyriadChief.Drum)
                Reward(p,MoonwatchSession.PickGood(SkyIslandLootCategory.General,5,Rng,new HashSet<int>()));
            int index=(int)chief;
            int chance=index<=(int)MyriadChief.Gates ? 10 : 40;
            bool roll=Story.Pity[index-1]>=7 || Rng.Next(100)<chance;
            bool paid=roll && Reward(p,ChiefPrizes[index]);
            if (MyriadRuntimeModule.Persistence?.RecordDrop(index,paid)!=true)
                Debug.LogWarning("[Myriad] failed to record exclusive prize "+chief);
            ModBehaviour.DevLog("[Myriad] reward "+chief+" chance="+chance+" misses="+Story.Pity[index-1]+" paid="+paid);
        }

        private static Vector3 Globe(MyriadPoint p)
        {
            return new Vector3(p.X,0,p.Z);
        }
        // 预警和伤害使用同一局部坐标系。先用地板、墙和连续可通行的短线段验证至少一处逃生点。
        private bool Telegraph(Duel d,MyriadHouse frame,MyriadStrike strike,Vector3 target,MyriadStrike? second=null)
        {
            // 针雨到墙为止。弹线画的是两排屋子的接缝，不按墙截。
            if (strike.Move==MyriadMove.Needles) strike=Fit(strike,frame.Position);
            var local=FlatPoint(target-frame.Position);
            if (!strike.Covers(local)) return false;
            for (float dist=.6f;dist<=4.6f*strike.Delay;dist+=.4f)
            {
                for (int i=0;i<12;i++)
                {
                    var axis=Quaternion.AngleAxis(i*30,Vector3.up)*Vector3.forward;
                    var step=axis*dist;
                    var safe=FlatPoint(target+step-frame.Position);
                    if (!strike.CanArm(local,safe,dist,false) || second.HasValue && second.Value.Covers(safe)) continue;
                    if (Physics.CapsuleCast(target+Vector3.up*.35f,target+Vector3.up*1.4f,.33f,axis,dist,
                        1<<6,QueryTriggerInteraction.Ignore)) continue;
                    if (!Physics.Raycast(target+step+Vector3.up*.46f,Vector3.down,.85f,
                        Duckov.Utilities.GameplayDataSettings.Layers.groundLayerMask,QueryTriggerInteraction.Ignore)) continue;
                    d.Cancel(this);
                    d.Frame=frame;
                    d.Started=Time.time;
                    d.Tell=new MyriadTell(strike,Time.time,local,safe,dist,false);
                    if (strike.Move==MyriadMove.Charge) d.Ink=new MyriadFxInk(frame.Root,strike,local);
                    else d.FX=fx.Warn(strike,frame.Root);
                    return true;
                }
            }
            return false;
        }
        private bool ResolveTell(Duel d,Vector3 target,Vector3 source,bool damage=true)
        {
            float age=Time.time-d.Started;
            if (d.Ink!=null) d.Ink.Charge(age);
            if (age<d.Tell.Strike.Delay) return false;
            bool hit=d.Tell.Resolve(Time.time,FlatPoint(target-d.Frame.Position),Cover(source,target),
                BossSkillDamageRules.IsDodging(shotOwner),ref impacts);
            if (hit && damage && d.Tell.Strike.HeavyDamage>0)
                BossSignatureStrike.Heavy(d.Actor,d.Tell.Strike.HeavyDamage,1,source);
            if (d.Ink!=null) { d.Ink.Dispose(); d.Ink=null; }
            d.FX=0;
            return true;
        }

        private void FireAt(Duel d,Vector3 aim)
        {
            var who=d.Actor;
            who.SetAimPoint(aim);
            if (Time.time<d.Cool) return;
            var gun=who.GetGun();
            if (!gun || !gun.muzzle || gun.IsReloading()) return;
            if (gun.BulletCount==0) { who.TryToReload();return; }
            if (d.Post.Slot.Chief==MyriadChief.Strings) CombatLine(d.Post,"B12.call");
            if (d.Post.Slot.Post==MyriadPost.Drummer) CombatLine(d.Post,"CALL.Drummer");
            who.Trigger(true,true,false);
            d.Triggered=true;
            d.Cool=Time.time+Mathf.Max(.5f,d.Post.AI.reactionTime);
        }

        private bool NightCharge(Duel d,MyriadHouse home,Vector3 at,Vector3 player)
        {
            Vector3 axis=(player-at).normalized;
            Vector3 end;
            if (!Navigation.TryNearest(Current,player+axis*2.5f,2.6f,out end) || Cover(at,end)) return false;
            var charge=MyriadStrike.Aim(MyriadMove.Charge,FlatPoint(at-home.Position),FlatPoint(axis),
                Vector3.Distance(at,end));
            if (!Telegraph(d,home,charge,player)) return false;
            CombatLine(d.Post,"B07.call");
            d.Origin=end-home.Position;
            d.Duty.Step=d.Duty.Count=0;
            d.Duty.Stop();
            return true;
        }

        private void NightPatrol(Duel d,MyriadHouse home,Vector3 at,Vector3 player)
        {
            if (Current!=MyriadDeck.Gallery) { d.Duty.Take(false); return; }
            if (d.Tell.Pending)
            {
                d.Duty.Stop();
                if (!ResolveTell(d,player,at)) return;
                d.Duty.Walk=0;
                d.Cool=Time.time+2;
                d.Follow=Time.time+1;
                d.Duty.Go(d.Frame.Position+d.Origin,true,2);
                return;
            }
            if (d.Night.Running && Time.time<d.Follow) return;
            if (!d.Night.Running && Time.time>=d.Cool && (at-player).sqrMagnitude<16*16 &&
                !Cover(at,player) && BossSignatureStrike.InView(d.Actor))
            {
                char beats=InkMark("watch");
                bool third=d.Night.NextCharge(beats);
                // 写成一更或二更也要冲得出去才敲。落脚处被堵，半秒后换个站位再看。
                if (third && !NightCharge(d,home,at,player)) d.Cool=Time.time+.5f;
                else
                {
                    d.Night.Knock(true,beats);
                    d.Stage=third?0:d.Stage+1;
                    sounds.Play("P01",d.Actor.transform);
                    d.Cool=Time.time+1.5f;
                    d.Duty.Knock=d.Cool;
                    if (third)
                    {
                        if (beats=='一') InkCue("watch","一更响，他冲了！","First clack. Here he comes!");
                        else if (beats=='二') InkCue("watch","二更响，他冲了！","Second clack. Here he comes!");
                        return;
                    }
                }
            }
            int before=d.Duty.East;
            Patrol(d.Duty,home,at,player,3.3f*d.Night.SpeedFactor);
            if (d.Duty.East>before)
            {
                if (d.Night.Running) CombatLine(d.Post,"B07.hurt");
                d.Night.Travel(MyriadGrid.Pitch);
            }
        }

        // 弹线落在两排的接缝。换位、桥上坠落、寻路和同拍保护与自然鼓共用一条路径。
        private void InkCut(Duel d,MyriadHouse home,Vector3 at,Vector3 player)
        {
            if (d.Tell.Pending)
            {
                if (!ResolveTell(d,player,d.Frame.Position+d.Origin)) return;
                d.Duty.Take(false);
                d.Cool=Time.time+10;
                if (!Navigation.Ready || shifting || TowerMoving || Traveling) return;
                int cell=Well.CellOf(d.Frame.Id);
                int line=cell/8;
                int other=MyriadGrid.Wrap(line+(d.Origin.z>0?1:-1),6);
                plan[0]=new MyriadShift(true,line,1);
                plan[1]=new MyriadShift(true,other,-1);
                planCount=2;
                var future=Well.Copy();
                future.Shift(plan[0]);
                future.Shift(plan[1]);
                BeginSlide(MyriadDeck.Well,future,player,SlideSource.InkLine);
                return;
            }
            if (SoundingBeat || Time.time<d.Cool || (at-player).sqrMagnitude>23*23 || Cover(at,player)) return;
            var room=Find(Current,player);
            float z=player.z-room.Position.z;
            var origin=new Vector3(0,0,z<0?-12:12);
            if (Mathf.Abs(z)<10.9f)
            {
                // 门内的目标先等他走向接缝，不对远处安全房间画一条打不到人的线。
                return;
            }
            var cut=MyriadStrike.Aim(MyriadMove.Cut,new MyriadPoint(-12,origin.z),new MyriadPoint(1,0),24);
            if (!Telegraph(d,room,cut,player)) return;
            d.Origin=origin;
            d.Duty.Take(true);
            d.Duty.Stop();
            CombatLine(d.Post,"B11.call");
            sounds.Play("B13",room.Position+origin);
        }

        private void CountShot(DuckovItemAgent agent)
        {
            if (disposed || !shotOwner || !(agent is ItemAgent_Gun)) return;
            // 鼓楼下方也可能正在挪排。已打出的枪照常打破休战，弹丸归入本枪，不能积到下一枪。
            EndDoorQuiet();
            ++shotNo;
            PlayerOpenedFire();
            var d=accountant;
            if (d==null || !ActivePost(d.Post) || d.Post.Home.Deck!=Current) { pellets.Clear(); return; }
            var at=d.Actor.transform.position;
            if ((at-shotOwner.transform.position).sqrMagnitude>35*35) { pellets.Clear(); return; }
            bool dodge=d.Counter.OnShot(shotNo);
            if (d.Counter.CountingAloud) CombatLine(d.Post,"B09.call");
            foreach (var pellet in pellets) if (pellet) numbered[pellet]=dodge;
            pellets.Clear();
            sounds.Play(dodge?"B15":"B14",at);
            if (!dodge) return;
            var veer=Vector3.Cross(Vector3.up,shotOwner.CurrentAimDirection).normalized;
            if (veer.sqrMagnitude<.5f) veer=d.Actor.transform.right;
            if (Cover(at,at+veer*2.5f)) veer=-veer;
            // 收桥时实际脚下的房可能已不是出生房，不能用出生房决定是否尝试原生冲刺。
            if (Tenants.DodgeWhilePinned(d.Actor,ref veer))
            {
                if (veer!=Vector3.zero && InSight(d.Actor)) fx.Play(MyriadFx.Joint,d.Actor.transform,at+Vector3.up,veer,.25f);
                d.Avoid=Time.time+.32f;
                return;
            }
            d.Actor.SetMoveInput(veer);
            d.Actor.Dash();
            if (!d.Actor.Dashing)
            {
                Vector3 to;
                if (Navigation.TryNearest(Current,at+veer*2.4f,1.6f,out to) && !Cover(at,to))
                {
                    if (InSight(d.Actor)) fx.Play(MyriadFx.Joint,d.Actor.transform,at+Vector3.up,veer,.25f);
                    d.Actor.SetPosition(to+Vector3.up*.03f);
                    Tenants.Register(d.Actor);
                }
            }
            d.Avoid=Time.time+.32f;
        }

        internal void NewMagazine(ItemAgent_Gun gun)
        {
            if (accountant!=null && gun && gun.Holder==shotOwner) accountant.Counter.Reload();
        }

        private static Vector3 OnPlane(Camera camera,MyriadPoint p,float y)
        {
            Vector3 at;
            MyriadView.FromFrame(camera,p.X,p.Z,y,out at);
            return at;
        }
        private void BackGun(Duel d,Vector3 at,Vector3 player)
        {
            d.Duty.Take(true);
            d.Duty.Stop();
            var weapon=d.Actor.GetGun();
            if (!weapon || !weapon.muzzle || !GameCamera.Instance || !GameCamera.Instance.renderCamera) return;
            var axis=at-player;
            axis.y=0;
            if (axis.sqrMagnitude<.01f) return;
            axis.Normalize();
            d.Actor.SetAimPoint(at+axis*20+Vector3.up*1.05f);
            if (d.Ready)
            {
                if (Time.time-d.Started<1) return;
                d.Ready=false;
                d.FX=0; // 蓄力结束，已发枪的两道红缝自行淡出。
                d.Follow=Time.time+.26f;
                FireAt(d,d.Exit);
                d.Cool=Time.time+2.2f;
                return;
            }
            if (Time.time<d.Cool || !BossSignatureStrike.InView(d.Actor)) return;
            var camera=GameCamera.Instance.renderCamera;
            Vector3 muzzle=weapon.muzzle.position;
            Vector3 m=MyriadView.ToFrame(camera,muzzle);
            Vector3 t=MyriadView.ToFrame(camera,new Vector3(player.x,muzzle.y,player.z));
            MyriadSeamShot trace;
            if (!MyriadSeamShot.TryTrace(new MyriadPoint(0,0),new MyriadPoint(1,1),new MyriadPoint(m.x,m.y),
                new MyriadPoint(m.x-t.x,m.y-t.y),out trace)) return;
            d.Exit=OnPlane(camera,trace.Exit,muzzle.y);
            d.Entry=OnPlane(camera,trace.Return,muzzle.y);
            if (Cover(at,d.Exit-Vector3.up) || Cover(d.Entry-Vector3.up,player)) return;
            d.Axis=(d.Exit-muzzle).normalized;
            d.Started=Time.time;
            d.Ready=true;
            CombatLine(d.Post,"B10.call");
            d.FX=fx.Seam(Root,d.Exit,d.Entry,true,1.1f);
        }

        internal void BeginChiefShot(Projectile bullet,ref ProjectileContext shot)
        {
            if (inkRounds.Count!=0) inkRounds.Remove(bullet);
            if (backs.Count!=0) backs.Remove(bullet);
            if (accountant!=null)
            {
                numbered.Remove(bullet);
                if (shot.realFromCharacter==shotOwner && shot.fromGunItemSetting && pellets.Count<128) pellets.Add(bullet);
            }
            if (gunner!=null && gunner.Actor && shot.realFromCharacter==gunner.Actor && Time.time<=gunner.Follow)
            {
                shot.traceTarget=null;
                shot.traceAbility=0;
                shot.direction=gunner.Axis;
                shot.distance=Mathf.Max(shot.distance,96);
                backs[bullet]=gunner;
            }
            BeginMirrorShot(bullet,ref shot);
        }
        internal void EndChiefShot(Projectile bullet,bool dead,ref float travelled,ref Vector3 start,TrailRenderer trail)
        {
            Duel d;
            ordinaryRound=seventhRound=false;
            if (dead && inkRounds.Count!=0) inkRounds.Remove(bullet);
            if (dead && numbered.Count!=0) numbered.Remove(bullet);
            if (backs.TryGetValue(bullet,out d))
            {
                if (dead || !d.Actor) { backs.Remove(bullet); return; }
                var excess=Vector3.Dot(bullet.transform.position-d.Exit,d.Axis);
                if (excess<0) return;
                backs.Remove(bullet);
                travelled=0;
                start=d.Entry+d.Axis*excess;
                MyriadItemRuntime.MoveAcrossSeam(bullet,trail,start);
                sounds.Play("E02",d.Entry);
            }
            EndMirrorShot(bullet,dead,ref travelled,ref start,trail);
        }

        partial void StartMaster(Duel duel);
        partial void TickMaster(Duel duel,MyriadHouse room,Vector3 at,Vector3 player);
        partial void MasterDown(Post p,DamageInfo info);
        partial void PauseMasters();
        partial void StopMasters();
        partial void BeginMirrorShot(Projectile bullet,ref ProjectileContext shot);
        partial void EndMirrorShot(Projectile bullet,bool dead,ref float travelled,ref Vector3 start,TrailRenderer trail);
        partial void StartTowerActor(Duel duel);
        partial void TickTower(Vector3 player);
        partial void StopTower();
        partial void TowerVictory();
        partial void PlayerOpenedFire();
    }

    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(ItemAgent_Gun),nameof(ItemAgent_Gun.BeginReload),new Type[] { })]
    internal static class MyriadAbacusReload
    {
        [HarmonyPostfix]
        private static void Postfix(ItemAgent_Gun __instance,bool __result)
        {
            if (__result) MyriadRoster.Live?.NewMagazine(__instance);
        }
    }

    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(Projectile),nameof(Projectile.Init),new Type[] {typeof(ProjectileContext)})]
    internal static class MyriadChiefBullet
    {
        [HarmonyPrefix]
        private static void Prefix(Projectile __instance,ref ProjectileContext _context)
        {
            var world=MyriadRoster.Live;
            if (world!=null) world.BeginChiefShot(__instance,ref _context);
        }
    }

    [BossRushPack(BossRushPackIds.Myriad)]
    [HarmonyPatch(typeof(Projectile),"UpdateMoveAndCheck",new Type[] {})]
    internal static class MyriadChiefReturn
    {
        [HarmonyPrefix]
        private static bool Prefix(Projectile __instance,Vector3 ___velocity,float ___traveledDistance,
            bool ___firstFrame,out bool __state)
        {
            __state=false;
            var world=MyriadRoster.Live;
            if (world==null) return true;
            // 首帧留给官方从枪口到出生点的补判，不能暂停后丢失这段碰撞。
            if (!___firstFrame && world.InkHoldsRound(__instance,___velocity,___traveledDistance)) return false;
            world.MovingRound(__instance);
            __state=true;
            return true;
        }

        [HarmonyPostfix]
        private static void Postfix(Projectile __instance,bool ___dead,ref float ___traveledDistance,
            ref Vector3 ___startPoint,TrailRenderer ___trail,bool __state)
        {
            if (!__state) return;
            var world=MyriadRoster.Live;
            if (world!=null) world.EndChiefShot(__instance,___dead,ref ___traveledDistance,ref ___startPoint,___trail);
        }
    }
}
