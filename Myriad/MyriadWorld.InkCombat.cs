using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        private float inkShieldCue, inkShadowCue, inkStepCue, inkStringCue, inkStringReady, inkGateCue;
        // 每趟跟随世界，不改弹速、阵营或射程。同一发不能被反复扣住。
        // Init 清掉弹池复用的旧身份，落锁、换层和退出清空整批。
        private readonly Dictionary<Projectile, MyriadShutter> inkRounds = new Dictionary<Projectile, MyriadShutter>();

        internal bool InkHoldsRound(Projectile shot, Vector3 velocity, float traveled)
        {
            if (shot.context.team == Teams.player || disposed) return false;
            bool closed = InkMark("gate") == '闸';
            if ((!closed && inkRounds.Count == 0) || shifting || Traveling || InCloset || !shotOwner) return false;
            MyriadShutter gate = default;
            if (inkRounds.Count != 0 && inkRounds.TryGetValue(shot,out gate))
            {
                if (!gate.Holding) return false;
                if (gate.Hold(Time.time,closed,false)) return true;
                inkRounds[shot] = gate;
                return false;
            }
            if (!closed || !HasInkFrame || !Team.IsEnemy(shot.context.team,shotOwner.Team)) return false;
            Vector3 at = shot.transform.position;
            // 官方单步最多模拟 40 毫秒，且不能越过剩余射程。只做一次门框判定。
            Vector3 step = Vector3.ClampMagnitude(velocity * Mathf.Min(Time.deltaTime,.04f),
                Mathf.Max(0,shot.context.distance-traveled));
            float phase = MyriadShutter.Nearest(FlatPoint(inkFrame.position-at),FlatPoint(step));
            if (!gate.Hold(Time.time,true,InkGateAt(at+step*phase))) return false;
            inkRounds[shot] = gate;
            if (Time.time >= inkGateCue)
            {
                inkGateCue = Time.time + 2;
                InkCue("gate","闸扣住了来弹，快让开！","Shots held at the gate. Step aside!");
            }
            return true;
        }

        private bool InkLantern(LightRun light, MyriadHouse room, Vector3 pos, Vector3 axis)
        {
            if (light.Shutter.Holding)
            {
                if (light.Shutter.Hold(Time.time,InkMark("gate") == '闸',false)) return true;
                light.Segment = -1;
            }
            if (!InkGateAt(pos))
            {
                light.Shutter = default;
                return false;
            }
            char flame = InkMark("flame");
            if (light.Cold ? flame == '火' : flame == '灭')
            {
                light.Cold = flame == '灭';
                light.Segment = -1;
                if (light.Cold) InkCue("flame","滚灯熄了，还在滚。","The lantern rolls on without a flame.");
                else InkCue("flame","滚灯又着了！","The rolling lantern is alight again!");
            }
            if (!light.Shutter.Hold(Time.time,InkMark("gate") == '闸',true)) return false;
            fx.Cancel(light.Fx);
            light.Fx = fx.InkLanternBody(room.Root,pos,axis,MyriadShutter.Duration,0);
            InkCue("gate","滚灯卡在闸里了，快过！","The gate caught the lantern. Go!");
            return true;
        }

        private bool InkPuppetWait(Duty d, char mark, bool watched, int runners, bool aside)
        {
            if (aside)
            {
                d.Wood = default;
                if (d.SpeedValue > 0) d.Pace(0);
                return true;
            }
            // 名额内按出场序号数前队。被盯住、倒下或落在断桥外的同伴不挡队尾。
            int earlier = runners & ((1 << d.Post.Slot.Member) - 1);
            int ahead = 0;
            for (; earlier != 0; earlier &= earlier - 1) ++ahead;
            bool wait = d.Wood.Wait(mark,watched,ahead,Time.deltaTime);
            if (d.Wood.Hurry && d.SpeedValue <= 0)
            {
                d.Pace(d.Post.Actor.CharacterWalkSpeed * 1.75f);
                if (Time.time >= inkStepCue)
                {
                    inkStepCue = Time.time + 3;
                    InkCue("puppet","攒下的脚步追上来了！","The wooden figures spend their saved steps!");
                }
            }
            else if (!d.Wood.Hurry && d.SpeedValue > 0) d.Pace(0);
            return wait;
        }

        // 单发只走一次线，霰弹和持续伤害共享短间隔。直接按现有反击结算，避免再次进入接收器。
        private void InkReturnAlongString(Health victim, float damage)
        {
            if (Time.time < inkStringReady || !shotOwner || !shotOwner.Health || shotOwner.Health.IsDead) return;
            bool onString = false;
            CharacterMainControl owner = null;
            foreach (var d in duties)
            {
                var p = d.Post;
                if (p.Home.Deck != Current || !ActivePost(p)) continue;
                if (p.Slot.Chief == MyriadChief.Strings) owner = p.Actor;
                if (p.Slot.Follows == MyriadChief.Strings && p.Actor.Health == victim) onString = true;
            }
            if (!onString || !owner) return;
            inkStringReady = Time.time + .18f;
            if (Time.time >= inkStringCue)
            {
                inkStringCue = Time.time + 3;
                InkCue("puppet","伤顺着线返给了牵线人。","The strings carried the hit back to the Puppeteer.");
            }
            InkBacklash(owner,Mathf.Min(damage * .6f,owner.Health.MaxHealth * .06f));
        }

        private void InkBacklash(CharacterMainControl actor, float amount)
        {
            if (!actor || !actor.Health || actor.Health.IsDead || !shotOwner || amount <= 0) return;
            var point = actor.transform.position + Vector3.up * .8f;
            if (InSight(actor)) fx.Play(MyriadFx.Joint,actor.transform,point,Vector3.up,.32f);
            actor.Health.Hurt(new DamageInfo(shotOwner)
            {
                damageType = DamageTypes.realDamage, damageValue = amount, damagePoint = point,
                damageNormal = Vector3.down
            });
        }

        // 压住的预告用百斗房局部坐标。移排能取消正在拉的抽屉，不能把上一屉变成第二件掉落。
        private MyriadStrike? inkStored;
        private Vector3 inkHatch;
        private char inkDrawer;
        private bool InkBlankDrawer { get { return inkDrawer == '白' && !inkStored.HasValue; } }

        private void ArmInkDrawer(Duel d, MyriadHouse room, char mark)
        {
            inkDrawer = mark;
            if (InkBlankDrawer || mark == '自')
            {
                // 没有伤害的这一屉不在玩家脚下画危险圈。
                fx.Cancel(d.FX);
                d.FX = 0;
                if (mark == '自') InkCue("drawer","这一屉朝着他自己。","This drawer is aimed at its owner.");
            }
            else if (inkStored.HasValue)
            {
                d.SecondTell = fx.Warn(inkStored.Value,room.Root);
                InkCue("drawer","一屉两招，抢一次就能拦下。","Two attacks in one drawer. Pull it to stop both.");
            }
        }

        private bool ResolveInkDrawer(Duel d, MyriadHouse room, Vector3 player)
        {
            if (InkBlankDrawer)
            {
                inkStored = d.Tell.Strike;
                inkHatch = d.Origin;
                d.Cancel(this);
                d.Cool = Time.time + 1;
                InkCue("drawer","空屉。刚才那一招压到了下一屉。","Empty. The attack carries over to the next drawer.");
                return true;
            }
            if (inkDrawer == '自')
            {
                inkStored = null;
                d.Cancel(this);
                d.Cool = Time.time + 2;
                InkBacklash(d.Actor,d.Actor.Health.MaxHealth * .06f);
                return true;
            }
            if (!inkStored.HasValue) return false;
            MyriadStrike first = inkStored.Value;
            inkStored = null;
            d.SecondTell = 0;
            Vector3 from = room.Position + new Vector3(inkHatch.x,0,inkHatch.z);
            if (first.HeavyDamage > 0 && first.Covers(FlatPoint(player - room.Position)) &&
                !Cover(from,player) && !BossSkillDamageRules.IsDodging(shotOwner) && impacts.Accept(Time.time))
                BossSignatureStrike.Heavy(d.Actor,first.HeavyDamage,1,from);
            return false;
        }
    }

    internal sealed partial class MyriadEffects
    {
        // 熄火时只留灯壳，不画火星和焦痕。闸停灯共用这段，停住时路程为零。
        internal int InkLanternBody(Transform anchor, Vector3 point, Vector3 heading, float seconds, float span)
        {
            var t = New(MyriadFx.Lantern,anchor,point,heading,seconds);
            try
            {
                t.Root.AddComponent<MeshFilter>().sharedMesh = kits.MeshFor("lamp_chief");
                t.Root.AddComponent<MeshRenderer>().sharedMaterial = kits.Material;
                var mesh = t.Transform;
                mesh.localScale = Vector3.one * 1.58f;
                var start = mesh.localPosition;
                var cross = Vector3.Cross(Vector3.up,heading);
                t.Draw = (track, age) =>
                {
                    float distance = span * Mathf.Clamp01(age / track.Lifetime);
                    mesh.localPosition = start + heading * distance + Vector3.up * .613f;
                    mesh.localRotation = Quaternion.AngleAxis(distance / .61f * Mathf.Rad2Deg,cross) *
                        Quaternion.LookRotation(heading) * Quaternion.Euler(0,0,90f);
                };
                return Start(t);
            }
            catch { Cancel(t.Id); throw; }
        }
    }
}
