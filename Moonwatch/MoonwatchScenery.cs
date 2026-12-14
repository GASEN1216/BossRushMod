using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using Duckov.Weathers;

namespace BossRush
{
    // 只在作者做好的立态实体上接官方受击层。原实体继续负责阻挡角色和视线。
    internal sealed class MoonwatchSceneryHit : MonoBehaviour
    {
        private DamageReceiver receiver;
        private Action<DamageInfo> apply;

        internal static void Attach(Collider shape, Action<DamageInfo> hit)
        {
            if (!shape || shape.isTrigger) return;
            var child = new GameObject("MoonwatchSceneryHit");
            child.transform.SetParent(shape.transform, false);
            child.layer = LayerMask.NameToLayer("DamageReceiver");
            var relay = child.AddComponent<MoonwatchSceneryHit>();
            relay.apply = hit;
            relay.receiver = child.AddComponent<DamageReceiver>();
            relay.receiver.OnHurtEvent = new UnityEvent<DamageInfo>();
            relay.receiver.OnHurtEvent.AddListener(relay.Notify);
            if (shape is BoxCollider box)
            {
                var sensor = child.AddComponent<BoxCollider>();
                sensor.center = box.center;
                // 同面命中时物理引擎不保证返回顺序，受击层需先于墙面。
                sensor.size = box.size + Vector3.one * .006f;
            }
            else if (shape is MeshCollider mesh && mesh.sharedMesh)
            {
                var sensor = child.AddComponent<MeshCollider>();
                sensor.sharedMesh = mesh.sharedMesh;
                child.transform.localScale = Vector3.one * 1.002f;
            }
            else throw new InvalidOperationException("景片实体 " + shape.name);
        }

        private void Notify(DamageInfo damage) { apply?.Invoke(damage); }
        private void OnDestroy()
        {
            if (receiver) receiver.OnHurtEvent.RemoveListener(Notify);
            apply = null;
        }
    }

    internal sealed partial class MoonwatchSession
    {
        private readonly Dictionary<string, string> pendingFalls = new Dictionary<string, string>();
        private bool kiln;
        private readonly Dictionary<string, float> falling = new Dictionary<string, float>();
        private readonly List<string> flatStep = new List<string>();
        private string rackFrom, rackTo;
        private float rackSlide;
        private float crusherTime, noisePeriod, rackPeriod, waterPeriod;

        private void BindScenery()
        {
            if (states == null) return;
            kiln = rng.Next(100) < 40;
            foreach (string id in navigation.States.Groups.Keys)
            {
                if (!id.StartsWith("flat_", StringComparison.Ordinal)) continue;
                var up = root.transform.Find("States/" + id + "/up");
                if (!up || !states.HasMotion(id)) throw new InvalidOperationException("景片 " + id);
                var flat = new MoonwatchFlat();
                var targets = up.GetComponentsInChildren<Collider>(true);
                if (targets.Length == 0) throw new InvalidOperationException("景片无实体 " + id);
                foreach (var target in targets)
                    MoonwatchSceneryHit.Attach(target, damage =>
                    {
                        if (!IsReady || region != "soundstage" || states.Current(id) != "up") return;
                        float push = damage.isExplosion ? damage.damageNormal.z : -damage.damageNormal.z;
                        if (flat.Hit(damage.isExplosion, push)) pendingFalls[id] = flat.Fall;
                    });
            }
            if (states.Current("racks") != null)
            {
                for (int i = 1; i <= 3; i++)
                {
                    int aisle = i;
                    var control = new GameObject("MoonwatchRackHandle" + i).transform;
                    control.SetParent(root.transform, false);
                    control.position = new Vector3(1240 + 23.75f + 9 * (i - 1), 0, 13);
                    var handle = MoonwatchDevices.Bind(control, 2, () => L10n.T("摇动密集架", "Turn the shelf crank"),
                        () => IsReady && region == "archive" && rackTo == null && states.Current("racks") != "aisle_" + aisle &&
                            !BetweenShelves(), () => TurnShelves(aisle));
                    handle.Operating = on =>
                    {
                        windingRack = on ? control : null;
                        if (on) sounds.Play("shelf_crank", control);
                    };
                }
            }
        }

        private static bool InRackSpace(Vector3 at)
        {
            return at.x > 1255 && at.x < 1291 && at.z > 13.6f && at.z < 35.4f;
        }

        private bool BetweenShelves()
        {
            if (InRackSpace(player.transform.position)) return true;
            foreach (var p in posts)
                if (p.Region == "archive" && p.Alive && InRackSpace(p.Actor.transform.position)) return true;
            return false;
        }

        private void TurnShelves(int aisle)
        {
            if (rackTo != null || BetweenShelves()) return;
            sounds.Play("shelf_crank", states.Mover("rack_3"));
            rackFrom = states.Current("racks");
            rackTo = "aisle_" + aisle;
            rackSlide = 0;
            for (int i = 3; i <= 8; i++) states.StartMotion("racks", "rack_" + i);
            Noise(states.Mover("rack_3"), 20);
            rackPeriod = 15;
        }

        private static void Impact(Health health, float fraction, Vector3 at)
        {
            if (!health || health.IsDead || health.Invincible) return;
            health.Hurt(new DamageInfo(null) { damageType = DamageTypes.realDamage,
                damageValue = health.MaxHealth * fraction, ignoreArmor = true, ignoreDifficulty = true, damagePoint = at });
        }

        private readonly List<CharacterMainControl> weatherTargets = new List<CharacterMainControl>();

        private void TickWaterContact()
        {
            var gear = MoonwatchRuntimeModule.Gear;
            if (gear == null || riding) return;
            var at = player.transform.position;
            string seep = region == "tunnel" ? states?.Current("seep") : null;
            bool rising = FloodPhase == "peak" || seep == "high";
            var weather = WeatherManager.GetWeather();
            bool rain = region == "main" && (weather == Weather.Rainy ||
                weather == Weather.Stormy_I || weather == Weather.Stormy_II);
            if (!rising && !rain && seep != "wet") return;
            // 百兽志清点也包含非岗哨敌人。露天只按附近战斗范围查，洪峰另查远处仍在活动的岗哨。
            gear.Nearby(at, 45, weatherTargets);
            weatherTargets.Add(player);
            foreach (var who in weatherTargets)
            {
                Vector3 pos = who.transform.position;
                bool surge = rising && navigation.InSurge(region, pos);
                if (surge || (rain && !world.Sheltered(pos)) || MoonwatchFieldRules.Wade(seep, pos.y))
                    gear.Soak(who);
                if (!surge) continue;
                bool mine = who == player;
                float damage = region == "tunnel" ? .08f : mine ? .2f : .25f;
                Impact(who.Health, mine && gear.Buoyant ? damage * .5f : damage, pos);
                if (!mine || region != "main") continue;
                Vector3 down = at + Vector3.back * .6f;
                float floor;
                if (world.TryGroundAt(down, out floor) && Mathf.Abs(floor-at.y) < .35f &&
                    !Physics.Linecast(at + Vector3.up * .5f, down + Vector3.up * .5f, 1 << MoonwatchWorld.WallLayer))
                    player.SetPosition(new Vector3(down.x, floor + .05f, down.z));
            }
            if (rising)
                foreach (var p in posts)
                {
                    if (!p.Alive || p.Sleeping || weatherTargets.Contains(p.Actor)) continue;
                    if (!navigation.InSurge(p.Region, p.Actor.transform.position)) continue;
                    gear.Soak(p.Actor);
                    Impact(p.Actor.Health, p.Region == "tunnel" ? .08f : .25f, p.Actor.transform.position);
                }
            weatherTargets.Clear();
        }

        private void TickScenery(float dt)
        {
            if (dt <= 0) return;
            if ((waterPeriod -= dt) <= 0)
            {
                waterPeriod = 1;
                TickWaterContact();
            }
            if (states == null) return;
            if (mixing && region == "main" && NearDistrict(player.transform.position, 35, 75, 60))
                states.Move("mixer", Mathf.Repeat(elapsed / 5, 1));
            // 命中回调只排队。离开摄影棚时仍要把在途的景片落到底。
            if (pendingFalls.Count != 0)
            {
                flatStep.Clear();
                flatStep.AddRange(pendingFalls.Keys);
                foreach (var id in flatStep)
                {
                    float age;
                    if (!falling.TryGetValue(id, out age))
                    {
                        states.StartMotion(id, id);
                        show?.Cue("flat_fall", 0, states.Mover(id).position);
                        sounds.Play("flat_fall", states.Mover(id));
                    }
                    float t = Mathf.Clamp01((age + dt) / .6f);
                    states.Blend(id, "up", pendingFalls[id], t*t);
                    if (t < 1) { falling[id] = age + dt; continue; }
                    states.Switch(id, pendingFalls[id], FloodPhase == "peak", Wet, closedDoors);
                    states.EndMotion(id, id);
                    pendingFalls.Remove(id);
                    falling.Remove(id);
                }
            }
            if (rackTo != null && !BetweenShelves())
            {
                rackSlide = Mathf.Min(1, rackSlide + dt / 2);
                for (int i = 3; i <= 8; i++)
                    states.Blend("rack_" + i, rackFrom, rackTo, Mathf.SmoothStep(0, 1, rackSlide));
                if (rackSlide >= 1)
                {
                    states.Switch("racks", rackTo, FloodPhase == "peak", Wet, closedDoors);
                    for (int i = 3; i <= 8; i++) states.EndMotion("racks", "rack_" + i);
                    rackTo = null;
                }
            }
            if (region == "archive" && (rackPeriod -= dt) <= 0)
            {
                rackPeriod = 15;
                foreach (var p in posts)
                    if (p.Region == region && p.Alive && p.AI && p.AI.searchedEnemy && !BetweenShelves())
                    {
                        TurnShelves(states.Current("racks") == "aisle_3" ? 1 : states.Current("racks") == "aisle_1" ? 2 : 3);
                        break;
                    }
            }
            if (region != "conveyor") return;
            var feet = player.transform.position;
            float x = feet.x - 1450, end = MoonwatchRooms.BeltEnd(x, feet.z);
            if (end > x && end > 0)
            {
                var next = feet + Vector3.right * Mathf.Min(10 * dt, end - x);
                Vector3 landingPoint;
                if (TryLanding("conveyor", next, out landingPoint) && (landingPoint-next).sqrMagnitude < .25f &&
                    !Physics.Linecast(feet + Vector3.up, landingPoint + Vector3.up, 1 << MoonwatchWorld.WallLayer))
                    player.SetPosition(landingPoint);
                if ((noisePeriod -= dt) <= 0) { Noise(player.transform, 25); noisePeriod = 1; }
            }
            if (!kiln)
            {
                if (crusherTime >= 0)
                {
                    states.Move("crusher", 1 - show.Travel("jaw_crusher", "off", "crusher_jaw", 1));
                    crusherTime = -1;
                }
                return;
            }
            float before = crusherTime;
            crusherTime = (crusherTime + dt) % 2;
            float jaw = crusherTime < 1 ? crusherTime : 2 - crusherTime;
            states.Move("crusher", SampleJaw(jaw));
            if (before < 1 && crusherTime >= 1 && Mathf.Abs(x - 50) < 1.5f && Mathf.Abs(feet.z - 16) <= 1.5f)
                Impact(playerHealth, .35f, feet);
        }
    }
}
