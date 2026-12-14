using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private sealed class Jet
        {
            internal Vector3 From, Direction;
            internal float Started;
            internal bool Hit, Sounded;
        }

        private sealed class Load
        {
            internal Transform Rotor;
            internal Vector3 Start, End;
            internal float Started;
            internal bool Landed;
        }

        private Post captain;
        private readonly List<Jet> streams = new List<Jet>(4);
        private readonly List<Load> loads = new List<Load>(5);
        private readonly MoonwatchGear.Adjustment wetFeet = new MoonwatchGear.Adjustment();
        private readonly MoonwatchGear.Adjustment wetSprint = new MoonwatchGear.Adjustment();
        private Transform emergency;
        private Light redBulb;
        private float nextOrder, blackoutUntil;
        private bool tripped, overhead, captainGreeted;
        private Vector3 impulse;
        private int plantOrders;

        private void PlantAttack(Post p)
        {
            var body = p.Actor;
            bool lifting = overhead && states != null && states.HasMotion("rotor");
            Vector3 mark = player.transform.position;
            if (lifting)
            {
                // 单一命中区不得吞掉出口，避让失败就改用水线。
                lifting = DropRotor(mark + (tripped ? Vector3.right * 2 : Vector3.zero));
                if (lifting && tripped) DropRotor(mark - Vector3.right * 2);
            }
            if (lifting)
            {
                show?.Act(body, "captain", "press_button");
                Shout(p, MoonwatchText.Line(rng.Next(2) == 0 ? "BS-06" : "BS-07"));
                sounds.Play("crane_bell", body.transform);
            }
            else
            {
                show?.Act(body, "captain", "turn_valve");
                Shout(p, MoonwatchText.Line(rng.Next(2) == 0 ? "BS-08" : "BS-09"));
                StartJet(mark, Vector3.right);
                if (tripped) StartJet(mark, Vector3.forward);
            }
            overhead = !lifting;
            plantOrders++;
            nextOrder = elapsed + (tripped ? 5 : 8);
        }

        private void TripPower()
        {
            tripped = true;
            blackoutUntil = elapsed + 3;
            nextOrder = blackoutUntil + 1;
            show?.Act(captain.Actor, "captain", "pull_switch");
            Shout(captain, MoonwatchText.Line("BS-10"));
            sounds.Play("blackout", captain.Actor.transform);
            emergency = new GameObject("PlantEmergency").transform;
            emergency.SetParent(root.transform, false);
            emergency.position = new Vector3(535, 2.55f, 22);
            show?.Loop("captain_blackout", 0, emergency);
            var lamp = new GameObject("EmergencyLight");
            lamp.transform.SetParent(emergency, false);
            lamp.transform.localPosition = Vector3.up * 4;
            redBulb = lamp.AddComponent<Light>();
            redBulb.enabled = false;
            redBulb.color = Color.red;
            redBulb.range = 23;
            redBulb.intensity = 3;
        }

        private void StartJet(Vector3 at, Vector3 direction)
        {
            at.y = 2.55f;
            at.x = Mathf.Clamp(at.x, 530, 539);
            at.z = Mathf.Clamp(at.z, 12, 30);
            var jet = new Jet { From = at - direction * 7, Direction = direction, Started = elapsed };
            streams.Add(jet);
            var cue = show?.Cue("captain_waterjet", 0, jet.From, 8.5f);
            if (cue) cue.transform.rotation = Quaternion.LookRotation(direction);
        }

        private bool DropRotor(Vector3 goal)
        {
            Transform source = states.Mover("rotor");
            if (!source || !source.GetComponentInChildren<Collider>(true)) return false;
            Vector3 floor;
            if (!TryLanding("G", goal, out floor) || !MoonwatchPlantRules.ClearOfDoors(floor.x, floor.z)) return false;
            foreach (var item in loads) if ((item.End - floor).sqrMagnitude < 9) return false;
            var rotor = Instantiate(source, root.transform, true);
            rotor.name = "DroppedRotor";
            var lift = new Load { Rotor = rotor, Started = elapsed, End = floor, Start = source.position + Vector3.up * 3 };
            rotor.position = lift.Start;
            rotor.gameObject.SetActive(true);
            loads.Add(lift);
            show?.Cue("captain_drop", 0, floor, 180);
            return true;
        }

        private void TickPlant(float dt)
        {
            if (dt <= 0 || captain == null) return;
            bool inside = region == "G";
            if (emergency)
            {
                if (captain.Dead)
                {
                    show?.Stop("captain_blackout", 0, emergency);
                    Destroy(emergency.gameObject);
                    emergency = null;
                }
                else redBulb.enabled = inside && elapsed >= blackoutUntil;
            }
            if (inside && captain.Alive && !captain.Sleeping && captain.AI)
            {
                if (!captainGreeted && captain.AI.searchedEnemy)
                {
                    captainGreeted = true;
                    Shout(captain, MoonwatchText.Line(((Story?.Current.Pages ?? 0) & 16) != 0 ? "BS-14" : "BS-05"));
                }
                var hp = captain.Actor.Health;
                if (!tripped && hp.CurrentHealth <= hp.MaxHealth * .5f) TripPower();
                else if (elapsed >= nextOrder && captain.AI.searchedEnemy) PlantAttack(captain);
            }
            if (loads.Count > 0) LowerLoads(inside);
            if (inside && states != null && states.HasMotion("plant_hook") && captain.Alive)
            {
                float t = Mathf.PingPong(elapsed / 7, 1);
                states.Move("plant_bridge", t);
                states.Move("plant_traveller", t);
                states.Move("plant_hook", t);
                var hook = states.Mover("plant_hook");
                hook.position += Vector3.right * Oscillation("overhead_crane", "hook_sway", "crane_rotor_01", elapsed);
            }
            bool wet = false;
            Vector3 feet = player.transform.position;
            for (int i = streams.Count - 1; i >= 0; i--)
            {
                Jet jet = streams[i];
                float age = elapsed - jet.Started;
                if (age > 8.35f) { streams.RemoveAt(i); continue; }
                if (age < 1 || !inside) continue;
                if (!jet.Sounded) { sounds.Play("jet_sweep", player.transform); jet.Sounded = true; }
                Vector3 relative = feet - jet.From;
                float along = Vector3.Dot(relative, jet.Direction);
                if (!MoonwatchPlantRules.InJet(along, Vector3.Cross(relative, jet.Direction).y)) continue;
                wet = true;
                if (age > 2.35f || jet.Hit) continue;
                jet.Hit = true;
                impulse += jet.Direction * 2.5f;
                Impact(playerHealth, .12f, feet);
            }
            wetFeet.Apply(player.CharacterItem, "WalkSpeed", -.3f, wet);
            wetSprint.Apply(player.CharacterItem, "RunSpeed", -.3f, wet);
            if (!inside) impulse = Vector3.zero;
            if (impulse.sqrMagnitude > .001f)
            {
                Vector3 step = Vector3.ClampMagnitude(impulse, Mathf.Min(.4f, dt * 8));
                Vector3 position;
                if (TryLanding("G", feet + step, out position) && (position - feet).sqrMagnitude <= .36f &&
                    !Physics.Linecast(feet + Vector3.up, position + Vector3.up, 1 << MoonwatchWorld.WallLayer))
                {
                    player.SetPosition(position);
                    impulse -= step;
                }
                else impulse = Vector3.zero;
            }
        }

        private void LowerLoads(bool inside)
        {
            if (siege && !MoonwatchGuardRules.InsidePlant(region))
            {
                foreach (var item in loads) if (item.Rotor) Destroy(item.Rotor.gameObject);
                loads.Clear();
                return;
            }
            foreach (var item in loads)
            {
                if (item.Landed || !item.Rotor) continue;
                float age = elapsed - item.Started;
                var target = item.End + Vector3.up * 1.36f;
                Vector3 raised = target + Vector3.up * 3;
                if (age < .6f)
                {
                    var carry = tripped ? "carry_two" : "carry_sway";
                    raised += Vector3.right * Oscillation("overhead_crane", carry, "crane_rotor_01", age);
                }
                float t = show.Travel("overhead_crane", "release", "crane_rotor_01", Mathf.Clamp01((age - .6f) / 1.2f));
                item.Rotor.position = Vector3.Lerp(Vector3.Lerp(item.Start, raised, age / 1.1f), target, age >= 1.5f ? 1 : t);
                if (age < 1.5f) continue;
                item.Landed = true;
                sounds.Play("rotor_drop", item.Rotor);
                if (!inside) continue;
                SkyIslandImpactFx.Shake(item.End, SkyIslandImpactFx.BossShake);
                Vector3 push = player.transform.position - item.End;
                push.y = 0;
                if (push.sqrMagnitude > 4) continue;
                impulse += (push.sqrMagnitude > .01f ? push.normalized : Vector3.right) * 2;
                Impact(playerHealth, .3f, item.End);
            }
            while (loads.Count > 3 && loads[3].Landed)
            {
                Destroy(loads[0].Rotor.gameObject);
                loads.RemoveAt(0);
            }
        }

        private void EndPlant()
        {
            wetFeet.Remove();
            wetSprint.Remove();
            streams.Clear();
            loads.Clear();
            captainGreeted = false;
            captain = null;
        }
    }
}
