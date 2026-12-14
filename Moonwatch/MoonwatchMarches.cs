using System;
using System.Collections.Generic;
using Duckov.Utilities;
using Duckov.Weathers;
using ItemStatsSystem;
using Pathfinding;
using UnityEngine;
using Role = BossRush.MoonwatchCombatTuning.Role;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private sealed class Route
        {
            internal string Id;
            internal Vector3[] Points;
            internal float[] Wait;
            internal float Start;
            internal int Stop;
            internal readonly MoonwatchWaypoint Cursor = new MoonwatchWaypoint();
            internal bool Done { get { return Cursor.Index >= Points.Length; } }
        }

        private Dictionary<string, MoonwatchRoutes.PathSpec> routes;
        private float forceAt = float.PositiveInfinity, herdAt = float.PositiveInfinity;
        private bool forceLaunched, convoyLaunched, herdLaunched, herdAudible;
        private int herdLeft, herdFamily = -1, attempts;
        private float herdDeadline;
        private bool intercepted;
        private Vector3 cargoAt;
        private Cabinet cargo;
        private string herdCourse;
        private BestiaryRaid herdOwner;
        private readonly HashSet<string> taken = new HashSet<string>();

        private void PlanMarches()
        {
            routes = MoonwatchRoutes.Read();
            if (firstJourney) return;
            if (rng.Next(100) < 30) forceAt = rng.Next(480, 721);
            if (WeatherManager.GetWeather() == Weather.Rainy && SkyIslandNight.IsNight(SkyIslandLighting.ClockHours()) &&
                rng.Next(2) == 0) herdAt = rng.Next(360, 841);
        }

        private Vector3 RoutePoint(Vector3 point)
        {
            bool upper = point.y > .5f;
            point.y = upper ? 5.5f : 0;
            NNConstraint search = NNConstraint.None;
            search.graphMask = navigation.Mask(upper ? "upper" : "main");
            search.constrainWalkability = search.walkable = true;
            search.distanceMetric = DistanceMetric.ClosestAsSeenFromAbove();
            var hit = AstarPath.active.GetNearest(point, search);
            if (hit.node == null || !hit.node.Walkable ||
                Mathf.Abs(hit.position.x - point.x) > 2 || Mathf.Abs(hit.position.z - point.z) > 2)
                throw new InvalidOperationException("路线离开导航面 " + point);
            return hit.position;
        }

        private Route Course(string id, float delay)
        {
            MoonwatchRoutes.PathSpec spec = routes[id];
            var points = Array.ConvertAll(spec.Points, RoutePoint);
            return new Route { Id = id, Points = points, Wait = spec.Wait, Start = elapsed + delay };
        }

        private void Depart(string id, int number, Role role)
        {
            var first = Course(id, 0);
            for (int i = 0; i < number; i++)
            {
                Vector3 home = first.Points[0] + Vector3.right * (i - 1) * .85f;
                var march = new Route { Id = id, Points = first.Points, Wait = first.Wait, Start = elapsed + i * .8f };
                if (id == "convoy")
                {
                    // 两个中控岗改派押运，避免在原岗额外生成两人。
                    var guard = posts.Find(p => p.Number == 8 + i && !p.Issued && !p.Busy);
                    if (guard != null)
                    {
                        guard.Home = home;
                        guard.March = march;
                        guard.Role = role;
                        continue;
                    }
                }
                posts.Add(new Post { Id = id + "_" + i, Role = role, Region = "main", Home = home, March = march });
            }
            ModBehaviour.DevLog("[Moonwatch] DEPART " + id + " size=" + number);
        }

        private string Farthest()
        {
            Vector3 at = player.transform.position;
            float best = -1;
            string chosen = null;
            foreach (Transform marker in root.transform.Find("Markers/StartPoints/PlayerSpawn"))
            {
                float distance = (at - marker.position).sqrMagnitude;
                if (distance <= best) continue;
                best = distance;
                chosen = "squad_" + marker.name;
            }
            return chosen;
        }

        private bool StillWalking(string prefix)
        {
            foreach (var p in posts)
                if (!p.Dead && p.March != null && p.March.Id.StartsWith(prefix, StringComparison.Ordinal)) return true;
            return false;
        }

        private static bool InsideMarket(Vector3 at)
        {
            float dx = at.x - 44, dz = at.z + 170;
            return dx * dx + dz * dz <= 34 * 34;
        }

        private void Intercept(Post guard)
        {
            if (intercepted || guard.March == null || guard.March.Id != "convoy" || guard.March.Done) return;
            intercepted = true;
            cargoAt = guard.Actor.transform.position;
            Vector3 ground;
            if (TryLanding("main", cargoAt, out ground)) cargoAt = ground;
            cargo = new Cabinet { Id = "convoy", Position = cargoAt, Kind = Kind.Convoy, Seed = rng.Next() };
            Recall(cargoAt, 2);
            foreach (var p in posts)
                if (p.March?.Id == "convoy") p.March = null;
            Stock(cargo);
        }

        private void TickMarches()
        {
            if (cargo != null && !cargo.Opened && !cargo.Loot) Stock(cargo);
            if (Event == MoonwatchEvent.Convoy && !convoyLaunched)
            {
                convoyLaunched = true;
                Depart("convoy", 2, Role.Transport);
            }
            if (!forceLaunched && elapsed >= forceAt)
            {
                forceLaunched = true;
                Depart(Farthest(), 3, Role.TaskForce);
            }
            if (elapsed < herdAt || forceAt < float.PositiveInfinity && (!forceLaunched || StillWalking("squad_"))) return;
            if (!herdLaunched)
            {
                herdOwner = BestiaryRuntimeModule.Current?.Raid;
                if (herdOwner == null || herdOwner.Biome != visitorMap) return;
                herdFamily = herdOwner.PickHerd(rng);
                if (herdFamily < 0) { herdAt = float.PositiveInfinity; return; }
                herdCourse = rng.Next(2) == 0 ? "herd_w" : "herd_e";
                herdLeft = rng.Next(4, 7);
                herdDeadline = elapsed + 90;
                herdLaunched = herdOwner.HerdActive = true;
            }
            if (elapsed >= herdDeadline || attempts >= 18) herdLeft = 0;
            if (herdLeft <= 0)
            {
                if (herdOwner != null && !StillWalking("herd_")) { herdOwner.EndCrossing(); herdOwner = null; }
                return;
            }
            if (herdOwner == null) return;
            var route = Course(herdCourse, 0);
            if (herdOwner.SendHerd(herdFamily, route.Points[0], actor =>
            {
                if (!IsReady) return;
                foreach (var seeker in actor.GetComponentsInChildren<Seeker>(true))
                    seeker.graphMask = navigation.Mask("main");
                var post = new Post { Id = route.Id + "_" + herdLeft, Region = "main", Role = Role.Transport, Issued = true,
                    Actor = actor, AI = actor.GetComponentInChildren<AICharacterController>(true), March = route };
                posts.Add(post);
                if (!herdAudible)
                {
                    herdAudible = true;
                    sounds.Play("herd", actor.transform);
                    sounds.Play("beast", actor.transform);
                }
                herdLeft--;
            }, () => IsReady && herdOwner != null && herdLeft > 0))
            {
                attempts++;
                herdAt = elapsed + 2;
            }
        }

        private void Walk(Post p)
        {
            var r = p.March;
            if (r.Done || elapsed < r.Start || !p.AI) return;
            int i = r.Cursor.Index;
            if (p.Role == Role.TaskForce && !CrossStorey(p, r, i)) return;
            Vector3 goal = r.Points[i];
            // 官方 AI 在空闲时会离开搜索点巡逻，导致等待计时反复重置。
            float remaining = Vector3.Distance(p.Actor.transform.position, goal);
            p.AI.patrolRange = 0;
            if (remaining <= 1.65f && r.Wait[i] > 0)
            {
                p.AI.patrolPosition = goal;
                p.AI.StopMove();
            }
            bool reached = r.Cursor.Tick(elapsed, remaining, 1.65f, r.Wait[i], _ =>
                {
                    if (p.AI.WaitingForPathResult()) return;
                    p.AI.patrolPosition = goal;
                    p.AI.MoveToPos(goal);
                });
            if (!reached) return;
            ModBehaviour.DevLog("[Moonwatch] WAYPOINT " + p.Id + " " + i + "/" + r.Points.Length);
            if (p.Role == Role.TaskForce && r.Wait[i] > 0)
            {
                if (r.Stop++ == 0) { Plunder(p, RiskIds[0]); Plunder(p, RiskIds[1]); }
                else Plunder(p, "vault");
            }
            if (!r.Done) return;
            if (r.Id == "repair")
            {
                p.March = null;
                p.AI.StopMove();
                p.AI.patrolPosition = goal;
                return;
            }
            if (p.Recalled)
            {
                p.AI.patrolRange = 3;
                p.AI.patrolPosition = goal;
                p.March = null;
                if (r.Id == "duty") return;
                if (r.Id == "recall") p.SearchEnds = elapsed + 40;
                else { p.Recalled = false; p.Inspect = 0; }
                return;
            }
            p.Dead = true;
            p.Unbind();
            p.Actor.gameObject.SetActive(false);
            Destroy(p.Actor.gameObject);
        }

        private bool CrossStorey(Post post, Route route, int index)
        {
            var points = routes[route.Id].Points;
            string layer = points[index].y == 0 ? "main" : "upper";
            if (post.Surface == layer) return true;
            if (index == 0) return false;
            // 上一点已经按实距到达。若因交战离开梯口，先回梯口，不能隔墙传送。
            Vector3 start = route.Points[index - 1];
            if (Vector3.Distance(post.Actor.transform.position, start) > 1.65f)
            {
                if (elapsed >= post.RetryAt && !post.AI.WaitingForPathResult())
                {
                    post.RetryAt = elapsed + 1.5f;
                    post.AI.patrolPosition = start;
                    post.AI.MoveToPos(start);
                }
                return false;
            }
            Vector3 end;
            if (!TryLanding(layer, route.Points[index], out end)) return false;
            LandPost(post, layer, end);
            return true;
        }

        private void LandPost(Post post, string layer, Vector3 end)
        {
            foreach (var seeker in post.Actor.GetComponentsInChildren<Seeker>(true))
            {
                seeker.CancelCurrentPathRequest();
                seeker.graphMask = navigation.Mask(layer);
            }
            post.Actor.SetPosition(end);
            post.AI.patrolPosition = end;
            post.AI.MoveToPos(end);
            post.Surface = layer;
        }

        private void Plunder(Post p, string id)
        {
            if (taken.Contains(id) || !p.Actor.CharacterItem || !p.Actor.CharacterItem.Inventory) return;
            var box = cabinets.Find(b => b.Id == id);
            if (box == null || box.Opened || box.Unlocked || !box.Loot && !Stock(box)) return;
            var bag = p.Actor.CharacterItem.Inventory;
            var stock = box.Loot.Inventory;
            foreach (Item item in new List<Item>(stock.Content))
            {
                if (item == null || item.Quality < 4 || item.TypeID >= SkyIslandEnemyArmoryRules.OwnItemMin) continue;
                item.Detach();
                try { bag.AddItem(item); }
                finally
                {
                    if (item.InInventory == bag) taken.Add(id);
                    else if (item.InInventory == null) stock.AddItem(item);
                }
                if (taken.Contains(id)) return;
            }
        }

        private int Recall(Vector3 at, int count, bool encircle = false, int shoulder = 0, int inspect = 0, bool lit = false)
        {
            int sent = 0;
            var nearby = new List<Post>(posts);
            nearby.Sort((a,b) => ((a.Alive ? a.Actor.transform.position : a.Home) - at).sqrMagnitude.CompareTo(
                ((b.Alive ? b.Actor.transform.position : b.Home) - at).sqrMagnitude));
            foreach (var p in nearby)
            {
                if (shoulder != 0 && (p.Home.x < 108 ? -1 : 1) != shoulder) continue;
                if (!p.Mobile || p.Dead || p.Busy || p.Recalled || p.Siege || p.March != null ||
                    p.Issued && (!p.Alive || p.AI.searchedEnemy)) continue;
                if (p.Sleeping) SetSleep(p, false);
                Wake(p);
                if (encircle)
                {
                    Vector3 position;
                    if (!TryLanding("main", at + Vector3.right * sent, out position)) continue;
                    AssignPosition(p, position, "main");
                    p.Siege = true;
                }
                else
                {
                    p.Recalled = true;
                    if (lit && sent == 0) Shout(p, L10n.T("灯底下有人！", "Someone's in the light!"));
                    p.Inspect = inspect;
                    p.HeldPost = false;
                    p.March = new Route { Id = "recall", Points = new[] { at }, Wait = new float[1] };
                }
                if (++sent == count) break;
            }
            return sent;
        }

        // 只在玩家隔着界外内层时调动包围人手。保留同一角色、状态、装备和掉落归属。
        private void AssignPosition(Post p, Vector3 at, string layer)
        {
            if (p.Alive)
            {
                p.AI.StopMove();
                p.AI.searchedEnemy = null;
                foreach (var seeker in p.Actor.GetComponentsInChildren<Seeker>(true))
                {
                    seeker.CancelCurrentPathRequest();
                    seeker.graphMask = navigation.Mask(layer);
                }
                p.Actor.SetPosition(at);
                p.AI.patrolPosition = at;
                p.AI.patrolRange = 3;
            }
            p.Home = at;
            p.Region = layer;
            p.Surface = "main";
            p.March = null;
            p.Recalled = false;
            p.Inspect = 0;
        }

        private float breachAt = float.PositiveInfinity;
        private int breached;

        private void BeginSiege()
        {
            if (siege) return;
            siege = true;
            breachAt = elapsed + 60;
            sounds.Play("siege", player.transform);
            show?.Loop("siege_slits", 0, root.transform.Find("Markers/Interact/door:G>main"));
            Status(L10n.T("【厂区扩音喇叭】主厂房失联！东西桥头、厂坪各班就位封锁——别让人跑出河心岛！",
                "[Plant Tannoy] Lost contact with the Main Powerhouse! West bridge, east bridge, yard squads — seal the island! Nobody gets out!"), false);
            Transform points = root.transform.Find("Markers/Spawn/siege");
            int sent = 0;
            for (int i = 171; i <= 173; i++) sent += Recall(points.Find("core-siege" + i).position, 2, true);
            Vector3 truck = points.Find("core-siege174").position;
            int number = MoonwatchGuardRules.Relief(sent);
            for (int i = 0; i < number; i++)
            {
                var unit = new Post { Id = "relief_" + i, Region = "main", Role = Role.Trooper, Siege = true,
                    Home = truck + Vector3.right * (i - 1) + Vector3.forward * (i % 2) };
                posts.Add(unit);
                BestiaryRuntimeModule.RegisterModGarrisonSlot(unit.Home, -1);
            }
        }

        private void TickBreach()
        {
            if (!siege || elapsed < breachAt) return;
            breachAt = float.PositiveInfinity;
            show?.Stop("siege_slits", 0, root.transform.Find("Markers/Interact/door:G>main"));
            if (!MoonwatchGuardRules.InsidePlant(region)) return;
            Vector3 outside = root.transform.Find("Markers/Interact/door:main>G").position;
            Vector3 inside = root.transform.Find("Markers/Interact/door:G>main").position;
            var candidates = posts.FindAll(p => p.Siege && p.Region == "main" && p.Alive);
            candidates.Sort((a,b) => (a.Actor.transform.position - outside).sqrMagnitude.CompareTo(
                (b.Actor.transform.position - outside).sqrMagnitude));
            foreach (Post p in candidates)
            {
                Vector3 landing;
                if (!TryLanding("G", inside + Vector3.right * (breached - 1) + Vector3.forward, out landing)) continue;
                AssignPosition(p, landing, "G");
                if (++breached == 3) break;
            }
            if (breached > 0)
                Status(L10n.T("【厂区扩音喇叭】里头没动静了——一队破南门进去搜！",
                    "[Plant Tannoy] Too quiet in there — breach team, through the south doors!"), false);
        }
    }
}
