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
        private readonly Dictionary<string, float> falling = new Dictionary<string, float>();
        private readonly List<string> flatStep = new List<string>();
        private string rackFrom, rackTo;
        private float rackSlide;
        private float crusherTime, noisePeriod, rackPeriod, waterPeriod;

        private void BindScenery()
        {
            if (states == null) return;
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

        /// <summary>
        /// 具名头目亲手打到你：fraction 是穿着这张图该有的护甲时掉几成，换成固定伤害走官方护甲，穿得更好就更肉。
        /// 机关、急流、窑火、塌方这些场地伤害仍走 Impact，不看护甲。
        /// </summary>
        private static void Strike(Health health, float fraction, Vector3 at)
        {
            if (!health || health.IsDead || health.Invincible) return;
            health.Hurt(new DamageInfo(null) { damageType = DamageTypes.normal,
                damageValue = BestiaryAbilityRules.Geared(fraction, MoonwatchCrewRules.GearTier, 0f), ignoreDifficulty = true, damagePoint = at });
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
            if (!rising) surgeHops = 0;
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
                if (!surge)
                {
                    if (who == player)
                    {
                        surgeHops = 0;
                        if (rising && surface == "main" && (region == "main" || region == "tunnel")) FreeFromFloodWall(pos, false, false);
                    }
                    continue;
                }
                bool mine = who == player;
                // 贴着 MW32 围栏、隔墙就是岸的人先送上岸，这一跳不冲也不扣血：先冲会把人冲进墙里，胶囊在墙两侧来回抖，
                // 抖到急流那一侧的那一下就先掉了血。离墙还远、急流冲得动的照常冲、照常掉血。
                if (mine && surface == "main" && FreeFromFloodWall(pos, true, true)) continue;
                if (mine && region == "main") PushAshore(at);
                // 洞里的急流不冲人，主图冲不动时（隔着常驻空气墙）也原地不动：被围住的朝墙后的岸跳一步，这一跳同样不扣血。
                if (mine && surface == "main" && (player.transform.position - pos).sqrMagnitude < .0001f && FreeFromFloodWall(pos, true, false))
                    continue;
                float damage = region == "tunnel" ? .08f : mine ? .2f : .25f;
                Impact(who.Health, mine && gear.Buoyant ? damage * .5f : damage, pos);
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

        // 冲上岸每秒一跳：每跳走剩余路程的 1/(SurgeHops-已推跳数)，限在原来往下游推的 0.6 米和 3 米之间，
        // 9 米内三跳到岸，再远就多推几跳，不会一跳好几米像瞬移。
        private const float SurgeDrift = .6f, SurgeLeap = 3f;
        private const int SurgeHops = 3;
        private int surgeHops;
        private readonly List<Vector3> shorePath = new List<Vector3>(64);
        private Func<Vector3, List<Vector3>, bool> shoreOpen;

        // 洪峰空气墙只拦人进急流。人已在急流里时，冲向最近的干地：直线通就直线冲，否则顺着导航面绕。
        // 找不到岸才按原样往下游推。
        private void PushAshore(Vector3 at)
        {
            if (shoreOpen == null) shoreOpen = ShoreOpen;
            if (navigation.TryShorePath(region, at, shorePath, shoreOpen))
            {
                Vector3 end = shorePath[shorePath.Count - 1];
                if (StraightAshore(at, end)) { shorePath.Clear(); shorePath.Add(end); }
                float length = 0;
                Vector3 from = at;
                foreach (var p in shorePath) { length += new Vector2(p.x - from.x, p.z - from.z).magnitude; from = p; }
                float left = Mathf.Clamp(length / Mathf.Max(1, SurgeHops - surgeHops++), SurgeDrift, SurgeLeap), floor;
                Vector3 to = shorePath[shorePath.Count - 1], a = at, b = to;
                from = at;
                foreach (var p in shorePath)
                {
                    float d = new Vector2(p.x - from.x, p.z - from.z).magnitude;
                    a = from;
                    b = p;
                    if (d >= left) { to = d > 0 ? Vector3.Lerp(from, p, left / d) : p; break; }
                    left -= d;
                    from = p;
                }
                // 沟底是平的、到岸边才抬起，按两端连线插出的高度会悬在半空：从这一段高的一端往下找地面，不低于低的一端半米。
                if (world.TryGroundAt(new Vector3(to.x, Mathf.Max(a.y, b.y) + .35f, to.z), out floor) && floor > Mathf.Min(a.y, b.y) - .5f)
                {
                    player.SetPosition(new Vector3(to.x, floor + .05f, to.z));
                    return;
                }
            }
            Vector3 down = at + Vector3.back * SurgeDrift;
            float below;
            if (world.TryGroundAt(down, out below) && Mathf.Abs(below - at.y) < .35f &&
                !Physics.Linecast(at + Vector3.up * .5f, down + Vector3.up * .5f, 1 << MoonwatchWorld.WallLayer))
                player.SetPosition(new Vector3(down.x, below + .05f, down.z));
        }

        // 直线上岸：中间没有实体墙，地面每半米高差不超过一个台阶，也不比两端更低处再低半米，免得冲过河槽。
        private bool StraightAshore(Vector3 from, Vector3 to)
        {
            if (world.SolidBetween(from + Vector3.up * .5f, to + Vector3.up * .5f)) return false;
            int n = Mathf.Max(1, Mathf.CeilToInt(new Vector2(to.x - from.x, to.z - from.z).magnitude / .5f));
            if (n > 60) return false;
            float low = Mathf.Min(from.y, to.y) - .5f, last = from.y;
            for (int k = 1; k <= n; k++)
            {
                Vector3 p = Vector3.Lerp(from, to, (float)k / n);
                float floor;
                if (!world.TryGroundAt(new Vector3(p.x, last + .35f, p.z), out floor) || floor < low || Mathf.Abs(floor - last) > .35f)
                    return false;
                last = floor;
            }
            return true;
        }

        // 上岸路线逐段查实体墙（洪峰空气墙不算），终点不能还算急流。
        private bool ShoreOpen(Vector3 at, List<Vector3> path)
        {
            if (navigation.InSurge(region, path[path.Count - 1])) return false;
            Vector3 from = at;
            foreach (var p in path)
            {
                if (world.SolidBetween(from + Vector3.up * .5f, p + Vector3.up * .5f)) return false;
                from = p;
            }
            return true;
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
            try { MoveValley(dt); }
            catch (Exception e) { TickFault("valley", e); }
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
                        // 灰从板子拍下去的那一片往两边挤：原点在落地那片的正中，+z 朝倒的方向，按板宽拉开。
                        Transform flat = states.Mover(id);
                        Vector3 way = pendingFalls[id] == "down_a" ? Vector3.forward : Vector3.back;
                        var dust = show?.Cue("flat_fall", 0, flat.position + way * 1.75f, Quaternion.LookRotation(way));
                        if (dust) dust.transform.localScale = new Vector3(4, 1, 1);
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
                // 只在真能往前送时接管位置，且只往前送：横向保留玩家自己的位置，不吸回导航中线。
                // 官方 SetPosition 每次清零速度，带上就走不动、到带尾往回斜走也离不开；这里只挪位置、保留速度。
                if (TryLanding("conveyor", next, out landingPoint) && landingPoint.x > feet.x + .001f && (landingPoint-next).sqrMagnitude < .25f)
                {
                    landingPoint.z = feet.z;
                    if (!Physics.Linecast(feet + Vector3.up, landingPoint + Vector3.up, 1 << MoonwatchWorld.WallLayer))
                    {
                        var mover = player.GetComponent<ECM2.CharacterMovement>();
                        if (mover) mover.SetPosition(landingPoint, false);
                        else player.SetPosition(landingPoint);
                    }
                }
                if ((noisePeriod -= dt) <= 0) { Noise(player.transform, 25); noisePeriod = 1; }
            }
            if (!kilnAtStart)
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
