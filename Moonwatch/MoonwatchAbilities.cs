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

        internal bool Soaked(CharacterMainControl who)
        {
            foreach (var entry in soaked) if (entry.Actor == who && Time.time < entry.End) return true;
            return false;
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
                        show.Cue("pressure_lance", 3, nozzle.position, nozzle.rotation);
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
            gear.Nearby(main.transform.position, 9, nearby, true);
            bool splash = false;
            foreach (var who in nearby)
            {
                if (!who || !who.Health || who.Health.IsDead) continue;
                Vector3 v = who.transform.position + Vector3.up * .75f - start;
                float z = Vector3.Dot(front, v);
                bool big = gear.Apart(who);
                if (big)
                {
                    if (!gear.Touches(who, start, start + front * reach, .4f, out v)) continue;     // 大家伙看水柱碰着身子没有
                    v -= start;
                }
                else if (z < 0 || z > reach || (v - z * front).sqrMagnitude > .64f) continue;
                if (Physics.Linecast(start, start + v, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) continue;
                Soak(who);
                bool boss = Unmoved(who);
                if (!boss) gear.Tools.Hold(who, .12f, true);     // 定住
                if (!boss) Shove(who, front);                    // 往前推
                Hit(who, 4, ElementTypes.physics, big ? start + v : (Vector3?)null);
                if (!splash)
                {
                    splash = true;
                    show.Cue("pressure_lance", 2, start + v, nozzle.rotation, 1);
                    sounds.Play("water_hit", nozzle);
                }
            }
            if (!splash && reach < 8) show.Cue("pressure_lance", 2, start + front * (reach - .1f), nozzle.rotation, 1);
        }

        // 首领和巢穴主：水柱冲不动、也定不住，闸刀也电不住，只吃伤害、湿身和灭火
        // （owner 2026-12-25 三次选项题定：「都推不动」「也跳过」、闸刀的 0.6 秒硬直「也去掉」）。
        // 往前推用的是官方 SetPosition，会让敌人的行为图从头来过；定住会停 AI。连着冲、连着劈，首领就一直出不了招。
        // 谁算首领全仓库只有这一份判断，和断界戟、奇点共用。
        private static bool Unmoved(CharacterMainControl who)
        {
            return BestiaryWeaponTraits.ImmuneToPlayerDisplacement(who);
        }

        private static void Shove(CharacterMainControl who, Vector3 front)
        {
            RaycastHit floor;
            var next = who.transform.position + front * .34f;
            if (!Physics.Raycast(next + Vector3.up * .5f, Vector3.down, out floor, .95f,
                GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore)) return;
            Vector3 landed = floor.point + Vector3.up * .04f;
            if (!Physics.CheckCapsule(landed + Vector3.up * .35f, landed + Vector3.up * 1.1f, .29f,
                GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) who.SetPosition(landed);
        }

        // at：大家伙碰着的那一点，伤害数字跳在那儿；普通敌人照旧跳在身子中间。
        private void Hit(CharacterMainControl who, float power, ElementTypes type, Vector3? at)
        {
            var info = new DamageInfo(main) { damagePoint = at ?? who.transform.position + Vector3.up * .7f, damageValue = power };
            info.AddElementFactor(type, 1);
            ReceiverDamageScaling.ApplyTo(who.Health, ref info);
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
            gear.Nearby(start, 20, nearby, true);
            CharacterMainControl first = null;
            Vector3 root = Vector3.zero;                            // 电弧往外跳的脚下那一点
            float best = float.MaxValue;
            struck.Clear();
            foreach (var who in nearby)
            {
                if (!who || !who.Health || who.Health.IsDead) continue;
                Vector3 delta = who.transform.position - start, chest = who.transform.position + Vector3.up;
                bool big = gear.Apart(who);
                if (big)
                {
                    chest = start + Vector3.up + front * 1.5f;      // 大家伙看身前这三米里碰着身子没有
                    if (!gear.Touches(who, chest, chest, 1.5f, out chest)) continue;
                    delta = chest - start;
                }
                else if (delta.sqrMagnitude > 9 || Vector3.Dot(delta.normalized, front) < .6427876f) continue;
                if (Physics.Linecast(start + Vector3.up, chest,
                        GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) continue;
                struck.Add(who);
                if (delta.sqrMagnitude < best) { best = delta.sqrMagnitude; first = who; root = chest - Vector3.up; }
                Shock(gear, who, big ? chest : (Vector3?)null);
            }
            if (!first) return;
            bool wet = false;
            foreach (var entry in soaked) if (entry.Actor == first) wet = true;
            for (int j = 0; j < (wet ? 2 : 1) && first; j++)
            {
                CharacterMainControl next = null;
                Vector3 from = root + Vector3.up;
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
                ArcAcross(root, next.transform.position, wet, Unmoved(next));
                sounds.Play("arc_jump", nozzle);
                Shock(gear, next, null);
                first = next;
                root = next.transform.position;
            }
        }

        // 电弧按两人的真实距离拉长，落点那一下抽搐也跟过去。预制体里弧的起点已经抬到胸口。
        // 抽搐分三下、共 0.6 秒，说的是「僵住了」，还留在原地不跟人走；首领电不住，只闪头一下。
        private void ArcAcross(Vector3 from, Vector3 to, bool wet, bool unmoved)
        {
            Vector3 way = to - from;
            float length = way.magnitude;
            if (length < .1f) return;
            var arc = show.Cue("breaker_blade", wet ? 4 : 3, from, Quaternion.LookRotation(way), 1);
            if (!arc) return;
            Transform span = arc.transform.Find(wet ? "Stage4_ChainArc_Wet/WetArcSpan_6mBase_ScaleZ" : "Stage3_ChainArc_Dry/ArcSpan_4mBase_ScaleZ"),
                end = arc.transform.Find(wet ? "Stage4_ChainArc_Wet/WetTargetStagger_0p6s" : "Stage3_ChainArc_Dry/TargetStagger_0p6s");
            if (span) span.localScale = new Vector3(1, 1, length / (wet ? 6 : 4));
            if (end) end.localPosition = new Vector3(0, .85f, length);
            if (!end || !unmoved) return;
            foreach (var sparks in end.GetComponentsInChildren<ParticleSystem>(true))
            {
                var emission = sparks.emission;
                emission.burstCount = 1;
            }
        }

        private void Shock(MoonwatchGear gear, CharacterMainControl target, Vector3? at)
        {
            if (!Unmoved(target)) gear.Tools.Hold(target, .6f, true);     // 电得僵住
            Hit(target, 65, ElementTypes.electricity, at);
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
