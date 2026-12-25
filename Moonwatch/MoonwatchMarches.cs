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
        private Post carrierA, carrierB, waitingCarrier;
        private float nextRally;
        private GameObject carriedCrate;
        private Quaternion cargoRotation = Quaternion.identity;
        private bool crateRequested;
        private readonly CarryPace paceA = new CarryPace(), paceB = new CarryPace();

        // 两人仍由官方 AI 寻路。沿用原型的 1.85 米/秒，靠近时后手慢下来，拉开时前手等。
        private sealed class CarryPace
        {
            private readonly MoonwatchGear.Adjustment walk = new MoonwatchGear.Adjustment();
            private readonly MoonwatchGear.Adjustment run = new MoonwatchGear.Adjustment();
            private float walkSpeed, runSpeed;

            internal void Match(CharacterMainControl actor, float factor)
            {
                if (walkSpeed <= 0)
                {
                    walkSpeed = Mathf.Max(.1f, actor.CharacterWalkSpeed);
                    runSpeed = Mathf.Max(.1f, actor.CharacterRunSpeed);
                }
                float speed = 1.85f * factor;
                walk.Apply(actor.CharacterItem, "WalkSpeed", Mathf.Min(1, speed / walkSpeed) - 1, true);
                run.Apply(actor.CharacterItem, "RunSpeed", Mathf.Min(1, speed / runSpeed) - 1, true);
            }

            internal void Clear()
            {
                walk.Remove();
                run.Remove();
                walkSpeed = 0;
            }
        }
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
                // 两个中控岗改派押运，避免在原岗额外生成两人。
                Post guard = id == "convoy" ? posts.Find(p => p.Number == 8 + i && !p.Issued && !p.Busy) : null;
                if (guard == null)
                {
                    guard = new Post { Id = id + "_" + i, Region = "main" };
                    posts.Add(guard);
                }
                guard.Home = home;
                guard.March = march;
                guard.Role = role;
                if (id != "convoy") continue;
                if (i == 0) carrierA = guard;
                else carrierB = guard;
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

        private static GameObject CargoModel(Transform parent)
        {
            var model = MoonwatchModels.Copy("mw_wooden_transport_crate", parent);
            if (model) model.transform.localScale = Vector3.one * .8f;
            return model;
        }

        // 官方 LootBoxPrefab 默认挂着烤鸡和托盘。只替换这两件外观，保留原箱、库存与交互。
        private void DressCargo(InteractableLootbox loot)
        {
            var body = loot.transform.Find("Model/BBQChicken");
            if (!body) return;
            var model = CargoModel(loot.transform);
            if (!model) return;
            model.transform.rotation = cargoRotation;
            foreach (var renderer in body.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
        }

        // 搬运时只有一份外观，随角色移动后的位置更新。截获时才由官方箱接管交互和库存。
        private void LateUpdate()
        {
            if (carrierA == null || carrierB == null || !IsReady) return;
            try { UpdateCarriers(); }
            catch (Exception e) { TickFault("convoy", e); }
        }

        private void UpdateCarriers()
        {
            if (!carrierA.Alive || !carrierB.Alive)
            {
                if (carriedCrate) carriedCrate.SetActive(false);
                return;
            }
            Vector3 a = carrierA.Actor.transform.position, b = carrierB.Actor.transform.position;
            var route = carrierA.March;
            int i = route.Cursor.Index, j = carrierB.March.Cursor.Index;
            bool aFirst = i > j || i == j && !route.Done &&
                (a - route.Points[i]).sqrMagnitude <= (b - route.Points[i]).sqrMagnitude;
            float gap = Vector3.Distance(a, b);
            // 拐角时两条路径可能分叉。让前手停稳，等后手回到箱边再走，防止来回交换领队。
            if (gap <= 1.25f) waitingCarrier = null;
            else if (gap >= 1.55f && waitingCarrier == null) waitingCarrier = aFirst ? carrierA : carrierB;
            if (waitingCarrier != null)
            {
                aFirst = waitingCarrier == carrierA;
                // 同一航段绕障分叉时，后手沿旧路径还能走出数米。改向只在远离同伴时发一次，
                // 保留 1.5 秒重试间隔，不改航点，也不把同伴的位置当成过点凭据。
                if (i == j && gap >= 1.55f && elapsed >= nextRally)
                {
                    Post follower = aFirst ? carrierB : carrierA;
                    Vector3 target = aFirst ? a : b;
                    Vector3 toward = target - follower.Actor.transform.position;
                    toward.y = 0;
                    if (follower.AI && !follower.AI.WaitingForPathResult() &&
                        Vector3.Dot(toward, follower.Actor.TargetVelocity) < 0)
                    {
                        nextRally = elapsed + 1.5f;
                        follower.AI.StopMove();
                        follower.AI.patrolPosition = target;
                        follower.AI.MoveToPos(target);
                    }
                }
            }
            float front = waitingCarrier != null ? 0 : Mathf.Clamp(1 + (1.15f - gap) * 2.2f, 0, 1.2f);
            float rear = Mathf.Clamp(1 + (gap - 1.15f) * 2.2f, .06f, 1.2f);
            paceA.Match(carrierA.Actor, aFirst ? front : rear);
            paceB.Match(carrierB.Actor, aFirst ? rear : front);
            Vector3 along = b - a;
            along.y = 0;
            if (along.sqrMagnitude > .01f) cargoRotation = Quaternion.LookRotation(along);
            // 两人都被官方视野遮蔽时，不能单独露出一只悬空的箱子。
            if (region != "main" || carrierA.Actor.Hidden && carrierB.Actor.Hidden)
            {
                if (carriedCrate && carriedCrate.activeSelf) carriedCrate.SetActive(false);
                return;
            }
            if (!carriedCrate)
            {
                if (crateRequested) return;
                crateRequested = true;
                carriedCrate = CargoModel(root.transform);
                if (!carriedCrate) return;
            }
            carriedCrate.transform.SetPositionAndRotation((a + b) * .5f + Vector3.up * .24f, cargoRotation);
            if (!carriedCrate.activeSelf) carriedCrate.SetActive(true);
        }

        private void ReleaseCarriers()
        {
            if (carriedCrate)
            {
                carriedCrate.SetActive(false);
                Destroy(carriedCrate);
                carriedCrate = null;
            }
            paceA.Clear();
            paceB.Clear();
            if (carrierA != null) carrierA.March = null;
            if (carrierB != null) carrierB.March = null;
            carrierA = carrierB = waitingCarrier = null;
            nextRally = 0;
            crateRequested = false;
        }

        private void Intercept(Post guard)
        {
            if (intercepted || guard.March?.Id != "convoy") return;
            intercepted = true;
            var partner = guard == carrierA ? carrierB : carrierA;
            Vector3 feet = guard.Actor.transform.position;
            Vector3 middle = partner != null && partner.Actor ? (feet + partner.Actor.transform.position) * .5f : feet;
            if (!TryLanding("main", middle, out cargoAt) && !TryLanding("main", feet, out cargoAt)) cargoAt = feet;
            cargo = new Cabinet { Id = "convoy", Position = cargoAt, Kind = Kind.Convoy, Seed = rng.Next() };
            Recall(cargoAt, 2);
            ReleaseCarriers();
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
            if (r.Id == "convoy")
            {
                var other = p == carrierA ? carrierB : carrierA;
                if (!other.Alive) return;
                if (waitingCarrier == p) return;
                // 后手到同伴处汇合仍走官方寻路，共用过点计时和重试节流。判定距离始终量到原航点。
                if (waitingCarrier == other && i >= other.March.Cursor.Index) goal = other.Actor.transform.position;
            }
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
            if (r.Id == "repair" || r.Id == "board")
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
            if (r.Id == "convoy")
            {
                Post partner = p == carrierA ? carrierB : carrierA;
                p.AI.patrolPosition = p.Actor.transform.position;
                p.AI.StopMove();
                if (!partner.March.Done) return;
                ReleaseCarriers();
                RetireWalker(partner);
            }
            RetireWalker(p);
        }

        private void RetireWalker(Post p)
        {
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
                RegisterPost(unit);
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
