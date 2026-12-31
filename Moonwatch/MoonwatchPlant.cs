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

        private const float PlantBodyRadius = .34f;
        private static readonly Vector3 PlantCapsuleBottom = Vector3.up * .38f;
        private static readonly Vector3 PlantCapsuleTop = Vector3.up * .78f;

        private sealed class Load
        {
            internal Transform Rotor;
            internal Vector3 Start, End;
            internal float Started, BottomOffset;
            internal float LandedAt = -1f;
            internal bool Landed { get { return LandedAt >= 0f; } }
        }

        private Post captain;
        private readonly List<Jet> streams = new List<Jet>(4);
        private readonly List<Load> loads = new List<Load>(5);
        private readonly RaycastHit[] rotorEscapeHits = new RaycastHit[24];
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
            lamp.transform.localPosition = Vector3.up * 5;
            redBulb = lamp.AddComponent<Light>();
            redBulb.enabled = false;
            redBulb.color = Color.red;
            redBulb.range = 23;
            redBulb.intensity = 9;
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
            if (!source) return false;
            Vector3 floor;
            if (!TryLanding("G", goal, out floor) || !MoonwatchPlantRules.ClearOfDoors(floor.x, floor.z)) return false;
            foreach (var item in loads) if ((item.End - floor).sqrMagnitude < 9) return false;
            var rotor = Instantiate(source, root.transform, true);
            rotor.name = "DroppedRotor";
            var lift = new Load { Rotor = rotor, Started = elapsed, End = floor, Start = source.position + Vector3.up * 3 };
            rotor.position = lift.Start;
            rotor.gameObject.SetActive(true);
            Physics.SyncTransforms();
            float bottom = float.PositiveInfinity;
            foreach (var shape in rotor.GetComponentsInChildren<Collider>())
                if (shape.enabled && !shape.isTrigger) bottom = Mathf.Min(bottom, shape.bounds.min.y);
            if (float.IsPositiveInfinity(bottom))
            {
                RetireRotor(rotor);
                return false;
            }
            lift.BottomOffset = bottom - rotor.position.y;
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
            if (impulse.sqrMagnitude > .001f && !player.Dashing)
            {
                Vector3 step = Vector3.ClampMagnitude(impulse, Mathf.Min(.4f, dt * 8));
                Vector3 position;
                if (TryLanding("G", feet + step, out position) && (position - feet).sqrMagnitude <= .36f &&
                    PlantFootingClear(position) && PlantPushClear(feet, position))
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
                foreach (var item in loads) RetireRotor(item.Rotor);
                loads.Clear();
                return;
            }
            // 半血双落点先按同一个受击位置结算，再处理脱困。
            Vector3 impactFeet = player.transform.position;
            foreach (var item in loads)
            {
                if (!item.Rotor || item.Landed || !LowerRotor(item, inside, impactFeet)) continue;
                sounds.Play("rotor_drop", item.Rotor);
                if (inside) RotorImpact(item, impactFeet);
            }
            for (int i = 0; i < loads.Count; i++)
            {
                Load item = loads[i];
                if (!item.Rotor) { loads.RemoveAt(i--); continue; }
                if (!item.Landed) continue;
                bool justLanded = item.LandedAt == elapsed;
                Vector3 feet = player.transform.position;
                // 落地考虑胶囊边缘。之后只有脚下已经进入转子才接管，允许正常贴着掩体走。
                bool trapped = inside && !playerHealth.IsDead && Mathf.Abs(feet.y - item.End.y) <= 1f &&
                    InsideRotorFootprint(feet, item.End, justLanded ? PlantBodyRadius : 0f);
                if (trapped && !ClearFromRotor(item, feet)) loads.RemoveAt(i--);
                if (justLanded || trapped) RemoveRotorBackups(item.End);
            }
            while (loads.Count > 3 && loads[3].Landed)
            {
                RetireRotor(loads[0].Rotor);
                loads.RemoveAt(0);
            }
        }

        private bool LowerRotor(Load item, bool inside, Vector3 feet)
        {
            float age = elapsed - item.Started;
            // 落点已贴地。按实体底缘定位，消除按枢轴固定抬高时留在转子下面的空隙。
            Vector3 target = item.End - Vector3.up * item.BottomOffset;
            if (age >= 1.5f)
            {
                item.Rotor.position = target;
                item.LandedAt = elapsed;
                Physics.SyncTransforms();
                return true;
            }
            Vector3 raised = target + Vector3.up * 3f;
            if (age < .6f)
            {
                string carry = tripped ? "carry_two" : "carry_sway";
                raised += Vector3.right * Oscillation("overhead_crane", carry, "crane_rotor_01", age);
            }
            float t = show.Travel("overhead_crane", "release", "crane_rotor_01", Mathf.Clamp01((age - .6f) / 1.2f));
            Vector3 next = Vector3.Lerp(Vector3.Lerp(item.Start, raised, age / 1.1f), target, t);
            // 预警内把掠过玩家的实体留在头顶。最后一拍才让落地伤害、击退和实体同时就位。
            if (inside && InsideRotorFootprint(feet, next, PlantBodyRadius))
                next.y = Mathf.Max(next.y, feet.y + PlantCapsuleTop.y + PlantBodyRadius - item.BottomOffset);
            item.Rotor.position = next;
            return false;
        }

        private void RotorImpact(Load item, Vector3 feet)
        {
            SkyIslandImpactFx.Shake(item.End, SkyIslandImpactFx.BossShake);
            Vector3 push = feet - item.End;
            push.y = 0f;
            if (push.sqrMagnitude > 4f) return;
            impulse += (push.sqrMagnitude > .01f ? push.normalized : Vector3.right) * 2f;
            Impact(playerHealth, .3f, item.End);
        }

        private bool ClearFromRotor(Load item, Vector3 feet)
        {
            impulse = Vector3.zero;
            Vector3 escape;
            if (!TryRotorEscape(item, feet, out escape))
            {
                // 两个转子或场地障碍可能围住人。撤掉这一件完整的障碍，让原地恢复通行。
                RetireRotor(item.Rotor);
                ModBehaviour.DevLog("[Moonwatch] ROTOR_REMOVED at=" + item.End);
                return false;
            }
            if (player.CurrentAction is CA_Dash dash && dash.Running)
            {
                dash.StopAction();
                player.SetForceMoveVelocity(Vector3.zero);
            }
            player.SetPosition(escape);
            ModBehaviour.DevLog("[Moonwatch] ROTOR_CLEAR from=" + feet + " to=" + escape);
            return true;
        }

        private static bool InsideRotorFootprint(Vector3 feet, Vector3 rotor, float clearance)
        {
            feet.y = rotor.y;
            float radius = MoonwatchPlantRules.RotorRadius + clearance;
            return (feet - rotor).sqrMagnitude < radius * radius;
        }

        private static bool PlantFootingClear(Vector3 feet)
        {
            return !Physics.CheckCapsule(feet + PlantCapsuleBottom, feet + PlantCapsuleTop, PlantBodyRadius,
                1 << MoonwatchWorld.WallLayer, QueryTriggerInteraction.Ignore);
        }

        private static bool PlantPushClear(Vector3 feet, Vector3 position)
        {
            Vector3 path = position - feet;
            return !Physics.CapsuleCast(feet + PlantCapsuleBottom, feet + PlantCapsuleTop, PlantBodyRadius,
                path.normalized, path.magnitude, 1 << MoonwatchWorld.WallLayer, QueryTriggerInteraction.Ignore);
        }

        private bool TryRotorEscape(Load item, Vector3 feet, out Vector3 escape)
        {
            Vector3 outward = feet - item.End;
            outward.y = 0f;
            outward = outward.sqrMagnitude > .01f ? outward.normalized : Vector3.right;
            for (float radius = 3f; radius <= 5f; radius += 1f)
            {
                // 先沿受击方向落脚，受墙、机组或另一件转子阻挡时再找两侧。
                for (int heading = 0; heading < 8; heading++)
                {
                    int turns = (heading + 1) / 2;
                    float angle = (heading % 2 == 0 ? -45f : 45f) * turns;
                    Vector3 requested = item.End + Quaternion.Euler(0f, angle, 0f) * outward * radius;
                    if (!TryLanding("G", requested, out escape) || Mathf.Abs(escape.y - item.End.y) > .4f ||
                        !PlantFootingClear(escape)) continue;
                    bool blocked = false;
                    foreach (var load in loads)
                        if (InsideRotorFootprint(escape, load.End, PlantBodyRadius))
                        {
                            blocked = true;
                            break;
                        }
                    if (blocked) continue;
                    Vector3 path = escape - feet;
                    int count = Physics.CapsuleCastNonAlloc(feet + PlantCapsuleBottom, feet + PlantCapsuleTop,
                        PlantBodyRadius, path.normalized, rotorEscapeHits, path.magnitude,
                        1 << MoonwatchWorld.WallLayer, QueryTriggerInteraction.Ignore);
                    if (count == rotorEscapeHits.Length) continue;
                    for (int j = 0; j < count; j++)
                    {
                        Collider hit = rotorEscapeHits[j].collider;
                        if (hit && hit.transform != item.Rotor && !hit.transform.IsChildOf(item.Rotor)) { blocked = true; break; }
                    }
                    if (!blocked) return true;
                }
            }
            escape = feet;
            return false;
        }

        private static void RetireRotor(Transform rotor)
        {
            if (!rotor) return;
            rotor.gameObject.SetActive(false);
            Destroy(rotor.gameObject);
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
