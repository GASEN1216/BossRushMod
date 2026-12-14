using System;
using System.Collections.Generic;
using Duckov.Utilities;
using ItemStatsSystem;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRush
{
    // 主角的两件手持道具。手上的表现与留在敌人身上的短时状态寿命不同。
    internal sealed class MoonwatchAbilities : IDisposable
    {
        private sealed class Wet
        {
            internal CharacterMainControl Actor;
            internal float End;
            internal readonly MoonwatchGear.Adjustment Walk = new MoonwatchGear.Adjustment();
            internal readonly MoonwatchGear.Adjustment Run = new MoonwatchGear.Adjustment();
            internal readonly MoonwatchGear.Adjustment Shock = new MoonwatchGear.Adjustment();
            internal GameObject Fx;
            internal float Repeat;
            internal void Clear()
            {
                if (Fx) UnityEngine.Object.Destroy(Fx);
                Walk.Remove();
                Run.Remove();
                Shock.Remove();
            }
        }

        private MoonwatchShow drops;
        private MoonwatchSounds drips;
        private float nextDrip;

        // 湿身可能比手持水枪存在更久，也可能只由下雨触发。每个目标只挂一份四秒粒子。
        private void Drip(Wet wet)
        {
            if (drops == null) drops = new MoonwatchShow(main.transform);
            if (wet.Fx) UnityEngine.Object.Destroy(wet.Fx);
            wet.Fx = drops.Cue("soaked", 0, wet.Actor.transform.position, 4);
            if (wet.Fx) wet.Fx.transform.SetParent(wet.Actor.transform, true);
            wet.Repeat = Time.time + 4;
            if (Time.time < nextDrip || (wet.Actor.transform.position - main.transform.position).sqrMagnitude > 64) return;
            if (drips == null) drips = new MoonwatchSounds(main.transform);
            drips.Play("soaked", wet.Actor.transform);
            nextDrip = Time.time + 4;
        }

        private void Dry()
        {
            drops?.Dispose();
            drops = null;
            drips?.Dispose();
            drips = null;
            nextDrip = 0;
        }

        private readonly List<Wet> soaked = new List<Wet>();
        private readonly List<CharacterMainControl> nearby = new List<CharacterMainControl>();
        private readonly HashSet<CharacterMainControl> struck = new HashSet<CharacterMainControl>();
        private CharacterMainControl main;
        private DuckovItemAgent held;
        private GameObject skin;
        private MoonwatchShow show;
        private MoonwatchSounds sounds;
        private bool blade, trigger, streaming, charged, charging;
        private float charge, pulse;
        private MoonwatchReservoir tank = new MoonwatchReservoir();
        private float lastHeld;
        private Transform nozzle;
        private GameObject jet;
        internal bool Active { get { return !ReferenceEquals(held, null) || soaked.Count > 0; } }

        internal void Listen(CharacterMainControl who)
        {
            if (ReferenceEquals(main, who)) return;
            Dispose();
            main = who;
            if (!main) return;
            main.OnHoldAgentChanged += Held;
            main.OnTriggerInputUpdateEvent += Trigger;
            Held(main.CurrentHoldItemAgent);
        }

        // 控制器和 Mod 的 Update 次序不固定。保留一帧按下样本，显式松开则立即停止。
        private int lastTriggerFrame = -2;

        private void Trigger(bool down, bool press, bool up)
        {
            if (blade || !held) return;
            if (up) lastTriggerFrame = -2;
            else if (down || press) lastTriggerFrame = Time.frameCount;
            trigger = Time.frameCount - lastTriggerFrame <= 1;
        }

        private void Held(DuckovItemAgent agent)
        {
            if (ReferenceEquals(held, agent)) return;
            ClearHand();
            if (!agent || !agent.Item || !main || main != CharacterMainControl.Main) return;
            int id = agent.Item.TypeID;
            blade = id == BossRushItemIds.MoonwatchBreakerBlade;
            if (!blade && id != BossRushItemIds.MoonwatchPressureLance) return;
            try
            {
                held = agent;
                skin = MoonwatchModels.Copy(blade ? "mw_breaker_blade" : "mw_pressure_lance", agent.transform, main);
                show = new MoonwatchShow(main.transform);
                sounds = new MoonwatchSounds(main.transform);
                nozzle = new GameObject("MoonwatchFocus").transform;
                nozzle.SetParent(main.transform, false);
                if (!blade && lastHeld > 0) tank.Stream(Mathf.Max(0, Time.time - lastHeld), false);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Moonwatch] held " + e.Message);
                ClearHand();
            }
        }

        private void ClearHand()
        {
            if (!blade && held) lastHeld = Time.time;
            held = null;
            lastTriggerFrame = -2;
            trigger = charging = charged = streaming = false;
            pulse = charge = 0;
            if (skin) Object.Destroy(skin);
            if (nozzle) Object.Destroy(nozzle.gameObject);
            skin = null;
            nozzle = null;
            jet = null;
            sounds?.Dispose();
            sounds = null;
            show?.Dispose();
            show = null;
            nearby.Clear();
            struck.Clear();
        }

        internal void Soak(CharacterMainControl who)
        {
            if (!who || !who.CharacterItem || !who.Health || who.Health.IsDead) return;
            var burn = GameplayDataSettings.Buffs.Burn;
            if (burn && who.HasBuff(burn.ID)) who.RemoveBuff(burn.ID, false);
            foreach (var entry in soaked)
                if (entry.Actor == who) { entry.End = Time.time + 4; return; }
            var wet = new Wet { Actor = who, End = Time.time + 4 };
            soaked.Add(wet);
            if (main) Drip(wet);
            wet.Walk.Apply(who.CharacterItem, "WalkSpeed", -.15f, true);
            wet.Run.Apply(who.CharacterItem, "RunSpeed", -.15f, true);
            wet.Shock.Apply(who.CharacterItem, "ElementFactor_Electricity", .4f, true);
        }

        internal void Tick(MoonwatchGear gear)
        {
            for (int i = soaked.Count - 1; i >= 0; i--)
            {
                var wet = soaked[i];
                if (wet.End > Time.time && wet.Actor && wet.Actor.Health && !wet.Actor.Health.IsDead)
                {
                    if (main && Time.time >= wet.Repeat) Drip(wet);
                    continue;
                }
                wet.Clear();
                soaked.RemoveAt(i);
                if (soaked.Count == 0) Dry();
            }
            if (ReferenceEquals(held, null)) return;
            if (!held || held != main.CurrentHoldItemAgent || !nozzle) { ClearHand(); return; }
            Vector3 front = main.CurrentAimDirection;
            front.y = 0;
            front = front.sqrMagnitude > .001f ? front.normalized : main.transform.forward;
            nozzle.SetPositionAndRotation(main.transform.position + Vector3.up * .75f + front * .38f, Quaternion.LookRotation(front));
            bool can = InputManager.InputActived && main.CanUseHand() && Duckov.UI.View.ActiveView == null &&
                held.gameObject.activeInHierarchy && LevelManager.Instance && !LevelManager.Instance.IsBaseLevel;
            if (blade) TickArc(gear, can && main.IsInAdsInput, front);
            else TickWater(gear, can && trigger && Time.frameCount - lastTriggerFrame <= 1, front);
        }

        private void TickWater(MoonwatchGear gear, bool down, Vector3 front)
        {
            float before = tank.Remaining;
            bool flow = tank.Stream(Time.deltaTime, down);
            if (before == 0 && tank.Remaining > 0) sounds.Play("water_refill", nozzle);
            if (streaming != flow)
            {
                streaming = flow;
                if (!flow)
                {
                    show.Stop("pressure_lance", 1, nozzle);
                    jet = null;
                    sounds.Stop("water_jet_loop");
                    if (tank.Remaining == 0)
                    {
                        show.Cue("pressure_lance", 3, nozzle.position);
                        sounds.Play("water_empty", nozzle);
                    }
                }
                else
                {
                    jet = show.Loop("pressure_lance", 1, nozzle);
                    sounds.Play("water_jet_loop", nozzle, true);
                    pulse = 0;
                }
            }
            if (!streaming) return;
            Vector3 start = nozzle.position;
            RaycastHit wall;
            float reach = Physics.Raycast(start, front, out wall, 8, GameplayDataSettings.Layers.wallLayerMask,
                QueryTriggerInteraction.Ignore) ? wall.distance : 8;
            if (jet) jet.transform.localScale = new Vector3(1, 1, reach / 8);
            if ((pulse -= Time.deltaTime) > 0) return;
            pulse += .2f;
            gear.Nearby(main.transform.position, 9, nearby);
            bool splash = false;
            foreach (var who in nearby)
            {
                if (!who || !who.Health || who.Health.IsDead) continue;
                Vector3 v = who.transform.position + Vector3.up * .75f - start;
                float z = Vector3.Dot(front, v);
                if (z < 0 || z > reach || (v - z * front).sqrMagnitude > .64f ||
                    Physics.Linecast(start, start + v, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) continue;
                Soak(who);
                gear.Tools.Hold(who, .12f, true);
                Vector3 landed;
                RaycastHit floor;
                var next = who.transform.position + front * .34f;
                if (Physics.Raycast(next + Vector3.up * .5f, Vector3.down, out floor, .95f,
                    GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore))
                {
                    landed = floor.point + Vector3.up * .04f;
                    if (!Physics.CheckCapsule(landed + Vector3.up * .35f, landed + Vector3.up * 1.1f, .29f,
                        GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) who.SetPosition(landed);
                }
                Hit(who, 4, ElementTypes.physics);
                if (!splash)
                {
                    splash = true;
                    show.Cue("pressure_lance", 2, start + v, 1);
                    sounds.Play("water_hit", nozzle);
                }
            }
        }

        private void Hit(CharacterMainControl who, float power, ElementTypes type)
        {
            var info = new DamageInfo(main) { damagePoint = who.transform.position + Vector3.up * .7f, damageValue = power };
            info.AddElementFactor(type, 1);
            who.Health.Hurt(info);
        }

        private void TickArc(MoonwatchGear gear, bool down, Vector3 front)
        {
            if (!down)
            {
                if (charging) EndCharge();
                charged = false;
                return;
            }
            if (charged) return;
            if (!charging)
            {
                charging = true;
                show.Loop("breaker_blade", 1, nozzle);
                sounds.Play("blade_charge_loop", nozzle, true);
            }
            charge += Time.deltaTime;
            if (charge < .8f) return;
            charged = true;
            EndCharge();
            Vector3 start = main.transform.position;
            var fx = show.Cue("breaker_blade", 2, start, 2);
            if (fx) fx.transform.rotation = Quaternion.LookRotation(front);
            sounds.Play("blade_arc", nozzle);
            GameManager.TimeScaleManager.EnterBulletTime(.06f);
            CameraShaker.Shake((front + Vector3.up * .3f) * .18f, CameraShaker.CameraShakeTypes.explosion);
            gear.Nearby(start, 20, nearby);
            CharacterMainControl first = null;
            float best = float.MaxValue;
            struck.Clear();
            foreach (var who in nearby)
            {
                if (!who || !who.Health || who.Health.IsDead) continue;
                Vector3 delta = who.transform.position - start;
                if (delta.sqrMagnitude > 9 || Vector3.Dot(delta.normalized, front) < .6427876f ||
                    Physics.Linecast(start + Vector3.up, who.transform.position + Vector3.up,
                        GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) continue;
                struck.Add(who);
                if (delta.sqrMagnitude < best) { best = delta.sqrMagnitude; first = who; }
                Shock(gear, who);
            }
            if (!first) return;
            bool wet = false;
            foreach (var entry in soaked) if (entry.Actor == first) wet = true;
            for (int j = 0; j < (wet ? 2 : 1) && first; j++)
            {
                CharacterMainControl next = null;
                Vector3 from = first.transform.position + Vector3.up;
                best = wet ? 64 : 16;
                foreach (var other in nearby)
                {
                    if (!other || struck.Contains(other) || !other.Health || other.Health.IsDead) continue;
                    var at = other.transform.position + Vector3.up;
                    float distance = (from - at).sqrMagnitude;
                    if (distance > best || Physics.Linecast(from, at, GameplayDataSettings.Layers.wallLayerMask,
                        QueryTriggerInteraction.Ignore)) continue;
                    best = distance;
                    next = other;
                }
                if (!next) break;
                struck.Add(next);
                var arc = show.Cue("breaker_blade", wet ? 4 : 3, from, 1);
                if (arc) arc.transform.LookAt(next.transform.position + Vector3.up);
                sounds.Play("arc_jump", nozzle);
                Shock(gear, next);
                first = next;
            }
        }

        private void Shock(MoonwatchGear gear, CharacterMainControl target)
        {
            gear.Tools.Hold(target, .6f, true);
            Hit(target, 65, ElementTypes.electricity);
        }

        private void EndCharge()
        {
            charging = false;
            charge = 0;
            show.Stop("breaker_blade", 1, nozzle);
            sounds.Stop("blade_charge_loop");
        }

        public void Dispose()
        {
            if (!ReferenceEquals(main, null))
            {
                main.OnHoldAgentChanged -= Held;
                main.OnTriggerInputUpdateEvent -= Trigger;
            }
            ClearHand();
            main = null;
            foreach (var wet in soaked) wet.Clear();
            soaked.Clear();
            Dry();
            lastHeld = 0;
            tank = new MoonwatchReservoir();
        }
    }
}
