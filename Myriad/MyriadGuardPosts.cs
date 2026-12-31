using System;
using UnityEngine;
using Object=UnityEngine.Object;
using Post=BossRush.MyriadRoster.Post;

namespace BossRush
{
    internal sealed partial class MyriadRoster
    {
        // 坐标来自 hall19 与 hall04_b 的通路节点。西南茶桌南侧留给玩家，东南残局桌不占座。
        private static Vector2 GuardPoint(int room,int seat)
        {
            if (room==19)
            {
                int sign=seat<2?-1:1;
                return (seat%2==0 ? new Vector2(6,4) : new Vector2(4,2))*sign;
            }
            switch (seat)
            {
                case 0:return new Vector2(-4.5f,4);
                case 1:return new Vector2(-4.5f,1.5f);
                case 2:return new Vector2(-2.7f,0);
                default:return new Vector2(-5.4f,-2.7f);
            }
        }

        // 已按本人的原枪型、武器档和弹药装配，只将这一把主武器握到手中。取枪不会再发一份。
        private static void DrawPrimary(CharacterMainControl actor)
        {
            var slot=SkyIslandEnemyArmory.WeaponSlot(actor.CharacterItem,true);
            var item=slot!=null ? slot.Content : null;
            if (!item || !item.GetComponent<ItemSetting_Gun>()) throw new InvalidOperationException("Missing guard primary");
            var gun=actor.GetGun();
            if (!gun || gun.Item!=item) gun=actor.agentHolder.ChangeHoldItem(item) as ItemAgent_Gun;
            if (!gun || gun.Item!=item) throw new InvalidOperationException("Guard primary not held");
        }
    }

    internal sealed partial class MyriadWorld
    {
        internal MyriadHouse GuardRoom(int member,out int seat)
        {
            int id=MyriadCombatTuning.GuardStation(member,!states.Current(MyriadSite.Armory).Baseline,
                states.Current(MyriadSite.Tea).Baseline,out seat);
            return ById[(int)MyriadDeck.Gallery,id];
        }

        private enum TeaPhase { Seated, Rising, Fetch, Drawing, Armed }
        private sealed class TeaGuest
        {
            internal Duty Duty;
            internal Post Post { get { return Duty.Post; } }
            internal MyriadHouse Home;
            internal TeaPhase Phase;
            internal float Began, Health;
            internal Transform Cup;
            internal Vector3 Facing, Saucer, Lean, Collect;
            // 仅在 LateUpdate 把实际枪模摆到墙边。枪仍由同一个持枪代理管，射击在取回前关闭。
            internal Transform Model, Socket;
            internal Vector3 At;
            internal Quaternion Turn;

            internal void Restore()
            {
                if (Model && Model.parent==Socket)
                {
                    Model.localPosition=At;
                    Model.localRotation=Turn;
                }
                Model=Socket=null;
            }

            internal void Release()
            {
                Restore();
                Duty.Lock(false);
                Duty.Take(false);
                if (Post.Actor) Post.Actor.SetRunInput(false);
            }
        }

        private readonly TeaGuest[] teaGuests=new TeaGuest[4];
        private bool teaAwake;

        private void SeatGuest(Post p)
        {
            int i=p.Seat,side=i<2?-1:1;
            var home=p.Home;
            var seat=new Vector3(p.Local.x,0,p.Local.y);
            var toward=(new Vector3(4*side,0,4*side)-seat).normalized;
            var tray=seat+toward*.93f+Vector3.up*.724f;
            float z=side*(i%2==0 ? 5.4f : 2.7f);
            var guest=teaGuests[i]=new TeaGuest
            {
                Duty=new Duty(p),Home=home,Began=Time.time,Health=p.Actor.Health.CurrentHealth,
                Facing=toward,Saucer=tray,Lean=new Vector3(side*9.19f,.36f,z),Collect=new Vector3(side*8.1f,0,z)
            };
            // 每位茶客只在第一次到场时做一只杯子，网格交给现有的茶具管理器回收。
            guest.Cup=Utensil(home.Visual,"GuestCup"+i,tray,g=>
            {
                g.Round(0,0,0,.074f,0,.026f,0x9BC5AF,12);
                g.Round(0,.068f,0,.105f,.077f,.118f,0xC5DBC9,12);
                g.Round(0,.115f,0,.084f,0,.009f,0xAF6128,12);
            });
            guest.Duty.Take(true);
            guest.Duty.Stop();
            p.Actor.Trigger(false,false,true);
            if (teaAwake) guest.Phase=TeaPhase.Fetch;
        }

        private void ForgetGuest(Post p)
        {
            if (p.Seat<0) return;
            var guest=teaGuests[p.Seat];
            if (guest==null || guest.Post!=p) return;
            guest.Release();
            if (guest.Cup) Object.Destroy(guest.Cup.gameObject);
            teaGuests[p.Seat]=null;
        }

        private void PauseTea()
        {
            foreach (var g in teaGuests)
            {
                if (g==null || g.Phase==TeaPhase.Armed) continue;
                g.Restore();
                g.Duty.Lock(false);
                if (g.Duty.Moving && ActivePost(g.Post)) g.Duty.Stop();
                if (g.Phase==TeaPhase.Drawing) g.Phase=TeaPhase.Fetch;
                if (g.Cup) g.Cup.localPosition=g.Saucer;
            }
        }

        // 层间切换和远处换岗可能发生在伸手的中途，离场的时间不能算成已经取回了枪。
        internal void TeaAttendance(Post post,bool active)
        {
            var guest=teaGuests[post.Seat];
            if (guest==null || guest.Post!=post || guest.Phase==TeaPhase.Armed) return;
            if (active)
            {
                guest.Duty.Take(true);
                guest.Duty.Stop();
                post.Actor.Trigger(false,false,true);
            }
            else
            {
                guest.Release();
                if (guest.Phase==TeaPhase.Drawing) guest.Phase=TeaPhase.Fetch;
                if (guest.Cup) guest.Cup.gameObject.SetActive(false);
            }
        }

        private void ClearTea()
        {
            foreach (var g in teaGuests) if (g!=null) ForgetGuest(g.Post);
            teaAwake=false;
        }

        internal bool FetchingGun(CharacterMainControl who)
        {
            if (!who || who.IsMainCharacter) return false;
            foreach (var g in teaGuests)
                if (g!=null && g.Phase!=TeaPhase.Armed && g.Post.Actor==who) return true;
            return false;
        }

        private void TickTea(Vector3 player)
        {
            if (Current!=MyriadDeck.Gallery || shifting || Traveling) return;
            if (!teaAwake)
            {
                foreach (var g in teaGuests)
                {
                    if (g==null || !ActivePost(g.Post)) continue;
                    var p=g.Post;
                    var at=p.Actor.transform.position;
                    // 发现玩家、同桌中弹、敌人索敌或收到戏台召集时，四人先拿回各自的枪再交还行为树。
                    if (!p.AI.searchedEnemy && !p.AI.noticed && p.Actor.Health.CurrentHealth>=g.Health &&
                        ((at-player).sqrMagnitude>8*8 || Find(Current,player)!=g.Home || Cover(at,player))) continue;
                    teaAwake=true;
                    break;
                }
            }
            foreach (var g in teaGuests)
            {
                if (g==null || g.Phase==TeaPhase.Armed) continue;
                var p=g.Post;
                if (!p.Alive || p.Home!=g.Home) { ForgetGuest(p); continue; }
                if (!ActivePost(p) || Tenants.Frozen(g.Home)) continue;
                var actor=p.Actor;
                var d=g.Duty;
                d.Take(true);
                if (g.Phase==TeaPhase.Seated && teaAwake)
                {
                    g.Phase=TeaPhase.Rising;
                    g.Began=Time.time;
                    d.Stop();
                }
                var at=actor.transform.position;
                var wall=g.Home.Position+g.Lean;
                if (g.Phase==TeaPhase.Seated)
                {
                    d.Lock(true);
                    actor.SetAimPoint(at+g.Facing*2+Vector3.up*.7f);
                    Pose(actor,MyriadPose.Tea,.21f);
                    continue;
                }
                if (g.Phase==TeaPhase.Rising)
                {
                    if (Time.time-g.Began<.42f) continue;
                    g.Phase=TeaPhase.Fetch;
                }
                if (g.Phase==TeaPhase.Fetch)
                {
                    var goal=g.Home.Position+g.Collect;
                    if ((at-goal).sqrMagnitude>.48f*.48f || (at-wall).sqrMagnitude>1.56f*1.56f)
                    {
                        if (Navigation.Ready) d.Go(goal,true,.44f);
                        continue;
                    }
                    d.Lock(true);
                    actor.SetRunInput(false);
                    actor.SetAimPoint(wall);
                    g.Phase=TeaPhase.Drawing;
                    g.Began=Time.time;
                    Pose(actor,MyriadPose.DrawGun,.68f);
                }
                if (g.Phase==TeaPhase.Drawing && Time.time-g.Began>=.68f)
                {
                    g.Phase=TeaPhase.Armed;
                    g.Release();
                }
            }
        }

        private static float SipLift(TeaGuest g)
        {
            float phase=Mathf.Repeat(Time.time-g.Began+g.Post.Seat*1.14f,5.4f);
            return Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Min(phase,2.36f-phase)*1.34f));
        }

        private static Vector3 CupAt(TeaGuest g)
        {
            Vector3 start=g.Home.Position+g.Saucer;
            var mouth=g.Post.Actor.transform.position+g.Facing*.346f+Vector3.up*.863f;
            return Vector3.Lerp(start,mouth,SipLift(g));
        }

        private Vector3 TeaGrip(CharacterMainControl actor,MyriadPose pose)
        {
            if (pose!=MyriadPose.Tea && pose!=MyriadPose.DrawGun) return Vector3.zero;
            if (pose==MyriadPose.Tea && keeperTea && partner!=null && partner.Actor==actor && retiredCup) return retiredCup.position;
            foreach (var g in teaGuests)
                if (g!=null && g.Post.Actor==actor)
                    return pose==MyriadPose.Tea?CupAt(g):g.Home.Position+g.Lean;
            return Vector3.zero;
        }

        private void RestoreTeaModels()
        {
            foreach (var g in teaGuests) g?.Restore();
        }

        private void PoseTeaModels()
        {
            foreach (var g in teaGuests)
            {
                if (g==null) continue;
                var p=g.Post;
                bool visible=Current==MyriadDeck.Gallery && ActivePost(p);
                bool seated=visible && g.Phase==TeaPhase.Seated && !shifting;
                if (g.Cup)
                {
                    if (g.Cup.gameObject.activeSelf!=visible) g.Cup.gameObject.SetActive(visible);
                    if (seated)
                    {
                        g.Cup.position=CupAt(g);
                        g.Cup.rotation=Quaternion.AngleAxis(-25*SipLift(g),Vector3.Cross(Vector3.up,g.Facing));
                    }
                    else { g.Cup.localPosition=g.Saucer; g.Cup.localRotation=Quaternion.identity; }
                }
                if (!visible || g.Phase==TeaPhase.Armed) continue;
                var gun=p.Actor.GetGun();
                if (!gun || !gun.muzzle) continue;
                var model=gun.transform;
                g.Restore();
                g.Model=model;
                g.Socket=model.parent;
                g.At=model.localPosition;
                g.Turn=model.localRotation;
                float draw=g.Phase==TeaPhase.Drawing?Mathf.SmoothStep(0,1,Mathf.Clamp01((Time.time-g.Began-.16f)/.48f)):0f;
                var forward=gun.muzzle.position-model.position;
                if (forward.sqrMagnitude<.001f) forward=gun.muzzle.forward;
                var up=Vector3.up+Vector3.right*Mathf.Sign(g.Lean.x)*.22f;
                var lean=Quaternion.FromToRotation(forward,up)*model.rotation;
                var hand=Vector3.Lerp(g.Home.Position+g.Lean,model.position,draw);
                model.SetPositionAndRotation(hand+Vector3.up*(.21f*Mathf.Sin(Mathf.PI*draw)),
                    Quaternion.Slerp(lean,model.rotation,draw));
            }
        }
    }
}
