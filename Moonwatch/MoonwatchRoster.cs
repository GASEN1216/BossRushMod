using System;
using System.Collections.Generic;
using BossRush.Utils;
using Duckov.Utilities;
using ItemStatsSystem;
using Pathfinding;
using UnityEngine;
using Role = BossRush.MoonwatchCombatTuning.Role;
using Identity = BossRush.MoonwatchCombatTuning.Identity;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private sealed class Post
        {
            internal string Id, Region, Surface = "main";
            internal int Number, Station, Inspect;
            internal bool Resting, WasArmed, Alerted, Raised, HeldPost;
            internal Vector3 Casualty;
            internal float SearchEnds;
            internal int Field;
            internal bool Napping, InDust;
            internal Vector3 LastSole;
            internal float ClearSight;
            internal WorkOrder Repairing;
            internal Identity Boss;
            internal Role Role;
            internal Vector3 Home;
            internal CharacterMainControl Actor;
            internal AICharacterController AI;
            internal bool Issued, Busy, Dead, Sleeping, Recalled, Music, Siege;
            internal float RetryAt, Hearing, Sight, NextOrder;
            internal bool Deaf;
            internal Route March;
            internal Action<DamageInfo> Handler;

            internal bool Alive
            {
                get { return !Dead && Actor && Actor.Health && !Actor.Health.IsDead; }
            }

            internal bool Mobile
            {
                get { return Boss == null && Region == "main" &&
                    (Role == Role.Patrol || Number >= 15 && Number <= 23); }
            }

            private float lostPlayerAt = -1f;

            internal void UpdateMusic(bool targetingPlayer, float distance, float now)
            {
                if (!Music)
                {
                    if (targetingPlayer && distance <= 35f)
                        Music = BossBgmCoordinator.AcquireBossBgm(Boss.Music, Actor);
                    return;
                }

                // 按该头目首次失去玩家目标的局内时刻计时，短暂绕开掩体不重播。
                if (targetingPlayer) lostPlayerAt = -1f;
                else if (lostPlayerAt < 0) lostPlayerAt = now;
                if (distance > 50f || (lostPlayerAt >= 0 && now - lostPlayerAt >= 8f)) StopMusic();
            }

            private void StopMusic()
            {
                if (Music && Boss != null) BossBgmCoordinator.ReleaseBossBgm(Boss.Music, Actor);
                Music = false;
                lostPlayerAt = -1f;
            }

            internal void Unbind()
            {
                if (Handler != null && Actor) Actor.BeforeCharacterSpawnLootOnDead -= Handler;
                Handler = null;
                StopMusic();
            }
        }

        private readonly List<Post> posts = new List<Post>();
        private readonly List<Post> deferredMarketGuards = new List<Post>(4);
        private bool captainPresent, firstJourney, siege;
        private float rosterTimer, elapsed;
        private int spawning;
        private static readonly int[] Awards =
        {
            BossRushItemIds.MoonwatchBreakerBlade, BossRushItemIds.MoonwatchAshTreads,
            BossRushItemIds.MoonwatchBearTrap, BossRushItemIds.MoonwatchBambooBasket,
            BossRushItemIds.MoonwatchGuideBullhorn, BossRushItemIds.MoonwatchLunarGoggles
        };

        // 守备槽与百兽志共用计划位置。行动队和过坝兽群不占守备槽。
        private void RegisterPost(Post post)
        {
            posts.Add(post);
            BestiaryRuntimeModule.RegisterModGarrisonSlot(post.Home, -1);
        }

        private void PrepareRoster()
        {
            captainPresent = rng.Next(100) < 60;
#if BOSSRUSH_DEV
            if (devCaptain.HasValue) captainPresent = devCaptain.Value;
#endif
            foreach (string group in new [] { "guard", "boss" })
            {
                foreach (Transform mark in root.transform.Find("Markers/Spawn/" + group))
                {
                    int n = 0;
                    if (mark.name.StartsWith("watch-", StringComparison.Ordinal)) int.TryParse(mark.name.Substring(6), out n);
                    if (!captainPresent && (n == 44 || n >= 49 && n <= 52)) continue;
                    var boss = group == "boss" ? MoonwatchCombatTuning.ByMarker(mark.name) : null;
                    if (group == "boss" && boss == null) throw new FormatException(mark.name);
                    string where = n >= 54 ? MoonwatchRooms.GuardLayer(n) : n == 53 ? "T" : n >= 45 ? "G" : n >= 40 ? "tunnel" : "main";
                    var post = new Post { Id = mark.name, Home = mark.position, Region = where, Number = n,
                        Boss = boss, Role = MoonwatchCombatTuning.Post(n),
                        Surface = mark.name == "field-102" || mark.name == "feimao" ? "roofs" : "main" };
                    if (mark.name == "field-100" || mark.name == "field-101" || mark.name == "field-102" || mark.name == "field-103")
                    {
                        post.Role = Role.Gang;
                        if (fair) { deferredMarketGuards.Add(post); continue; }
                    }
                    if (n == 49) captain = post;
                    RegisterPost(post);
                }
            }
            if (!captainPresent)
            {
                var desk = posts.Find(p => p.Number == 8);
                if (desk != null)
                {
                    var standIn = new Post { Id = "control_office", Role = Role.Trooper, Region = "main",
                        Home = desk.Home + Vector3.right * 2 };
                    RegisterPost(standIn);
                }
            }
            PreparePosts();
            PrepareStreet();
            PrepareValley();
            PrepareVisitors();
            PlanMarches();
        }

        private void RestoreMarketGuards()
        {
            if (deferredMarketGuards.Count == 0) return;
            foreach (var post in deferredMarketGuards) RegisterPost(post);
            deferredMarketGuards.Clear();
            PrepareStreetGang();
        }

        private void TickRoster(float dt)
        {
            if (dt <= 0) return;
            elapsed += dt;
            if (elapsed >= relayDue) TickPowerLine();
            if (carryingRadio && answerPoint) answerPoint.position = player.transform.position;
            if ((rosterTimer -= dt) > 0) return;
            rosterTimer = .25f;
            TickWatch();
            TickCrew();
            TickMarches();
            TickStreet();
            TickPens();
            try { TickValley(); }
            catch (Exception e) { TickFault("valley", e); }
            int active = 0, plant = 0, cleared = 0;
            Vector3 at = player.transform.position;
            Post next = null;
            float best = float.MaxValue;
            for (int i = 0; i < posts.Count; i++)
            {
                Post p = posts[i];
                if (p.Region == "G")
                {
                    plant++;
                    if (p.Dead) cleared++;
                }
                if (p.Dead || p.Busy || elapsed < p.RetryAt) continue;
                bool travel = p.March != null && !p.March.Done;
                if (!p.Issued)
                {
                    float distance = Vector3.Distance(at, p.Home);
                    if (!travel && !p.Siege && !p.Recalled)
                    {
                        if (p.Region != region) continue;
                        if (p.Region == "main" && distance > 55) continue;
                    }
                    float priority = travel || p.Recalled || p.Siege ? -100 :
                        p.Boss != null ? distance - 18 : distance;
                    if (priority < best) { best = priority; next = p; }
                    continue;
                }
                if (!p.Alive) { p.Dead = true; p.Unbind(); continue; }
                float d = Vector3.Distance(at, p.Actor.transform.position);
                if (p.AI) EnforceBoundary(p, at);
                if (p.Station > 0 && !p.Sleeping) WatchPost(p, d);
                if (p.Napping && !p.Sleeping && d <= 1.3f) Rouse(p);
                if (p.Inspect != 0) InspectPost(p);
                if (p.Recalled && p.Repairing == null && p.March == null && elapsed >= p.SearchEnds && !p.AI.searchedEnemy)
                {
                    p.March = new Route { Id = "return", Points = new[] { p.Home }, Wait = new float[1] };
                    travel = true;
                }
                bool engaged = p.AI && p.AI.searchedEnemy;
                if (p.March?.Id == "convoy")
                {
                    if (InsideMarket(p.Actor.transform.position))
                    {
                        p.AI.searchedEnemy = null;
                        p.AI.PutBackWeapon();
                        engaged = false;
                    }
                    else if (engaged) { Intercept(p); travel = false; }
                }
                bool mustWake = travel || p.March?.Id == "convoy" || p.Recalled || p.Siege || engaged || p.Boss != null;
                // 观测室四层叠在同一块地上，只开玩家所在那层的碰撞（MoonwatchWorld.FocusShaft）；别层的人在追人也要睡，否则掉出世界。
                bool stacked = MoonwatchWorld.Shaft(p.Region) && p.Region != region;
                bool sleep = stacked || !mustWake && (p.Region != region || d > (p.Sleeping ? 55 : 65));
                if (sleep != p.Sleeping)
                {
                    if (!sleep && active >= 12 && !mustWake) continue;
                    SetSleep(p, sleep);
                }
                if (p.Sleeping) continue;
                if (p.Region == region && d <= 65) active++;
                if (p.Boss?.Music != null)
                    p.UpdateMusic(p.Region == region && engaged && p.AI.searchedEnemy == player.mainDamageReceiver, d, elapsed);
                if (travel && !engaged) Walk(p);
            }
            if (!siege && plant > 0 && cleared == plant && MoonwatchGuardRules.InsidePlant(region)) BeginSiege();
            if (next != null && spawning == 0 && (active < 12 || next.March != null || next.Siege || next.Boss != null))
                CreateGuard(next);
        }

        private static void SetSleep(Post post, bool sleep)
        {
            if (!post.Actor) return;
            if (!sleep) SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(post.Actor);
            post.Actor.gameObject.SetActive(!sleep);
            if (!sleep && post.Resting) post.Actor.SetSleeping(true);
            post.Sleeping = sleep;
        }

        private async void CreateGuard(Post p)
        {
            CharacterRandomPreset copy = null;
            CharacterMainControl actor = null;
            bool keep = false;
            spawning++;
            p.Busy = true;
            try
            {
                Vector3 position;
                string layer = p.Region == "main" ? p.Surface : p.Region;
                if (!TryLanding(layer, p.Home, out position)) throw new InvalidOperationException("落点不可达 " + p.Home);
                string preset = PatrolSource(p) ?? MoonwatchCombatTuning.Source(p.Boss, p.Role);
                var source = BestiaryData.OfficialPreset(preset);
                if (!source) throw new InvalidOperationException(preset);
                copy = Instantiate(source);
                copy.name = source.name + "(Clone) BossRush_Moonwatch_" + p.Id;
                MoonwatchCombatTuning.Tune(copy, p.Boss, p.Role);
                if (Civilian(p)) copy.team = Teams.middle;
                actor = await copy.CreateCharacterAsync(position, Vector3.forward, -1, null, false);
                if (!IsReady || p.Dead) return;
                if (!actor) throw new InvalidOperationException(preset);
                var ai = actor.GetComponentInChildren<AICharacterController>(true);
                var seekers = actor.GetComponentsInChildren<Seeker>(true);
                if (!ai || seekers.Length == 0) throw new InvalidOperationException("AI " + preset);
                foreach (var seeker in seekers)
                {
                    seeker.CancelCurrentPathRequest();
                    seeker.graphMask = navigation.Mask(layer);
                }
                SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(actor);
                actor.SetTeam(Civilian(p) ? Teams.middle : copy.team == Teams.middle ? Teams.scav : copy.team);
                if (!Civilian(p) && !Team.IsEnemy(actor.Team, Teams.player)) actor.SetTeam(Teams.wolf);
                actor.transform.SetParent(root.transform, true);
                actor.gameObject.AddComponent<TidegatePresetOwner>().Preset = copy;
                copy = null;
                if (p.Boss == null && p.Role != Role.TaskForce)
                {
                    bool heavy = p.Role == Role.Plant || p.Role == Role.Escort || p.Role == Role.Warden || p.Role == Role.Observatory;
                    EnemyOutfitKit.Equip(actor, "Helmat", heavy ? 43 : p.Role == Role.Patrol ? 138 : 1144);
                    EnemyOutfitKit.Equip(actor, "Armor", heavy ? 2 : p.Role == Role.Patrol ? 32 : 33);
                    if (heavy || p.Role == Role.Sentry) SkyIslandEnemyArmory.Arm(actor, SkyIslandEnemyTier.Scav);
                }
                if (p.Boss != null) MoonwatchModels.Dress(actor, p.Boss.Marker);
                p.Actor = actor;
                p.AI = ai;
                if (mixing && (p.Number == 25 || p.Number == 26))
                {
                    p.Actor.SetAimPoint(p.Actor.transform.position + Vector3.right * 5);
                    p.Actor.movementControl.ForceSetAimDirectionToAimPoint();
                }
                if (p.Station != 0) StartWatch(p);
                if (p.Field == 119 && !p.Raised)
                {
                    p.Napping = p.Resting = true;
                    p.WasArmed = p.AI.defaultWeaponOut;
                    p.AI.PutBackWeapon();
                    p.AI.enabled = false;
                    p.Actor.SetSleeping(true);
                }
                p.Handler = damage =>
                {
                    CountRescue(p, damage);
                    BeforeGuardLoot(p);
                };
                actor.BeforeCharacterSpawnLootOnDead += p.Handler;
                keep = p.Issued = true;
                BestiaryRuntimeModule.RegisterModGarrisonCharacter(actor);
                StormSurgeMapBuff.OnModGarrison(actor, p.Boss?.BossId);
                RaidTierEnemyScaling.OnModGarrison(actor, p.Boss?.BossId);
                ModBehaviour.DevLog("[Moonwatch] POST " + p.Id + " " + preset + " " + actor.Team + " at " + position);
            }
            catch (Exception e)
            {
                if (IsReady) Debug.LogWarning("[Moonwatch] " + p.Id + " " + e.Message);
                p.RetryAt = elapsed + 15;
            }
            finally
            {
                if (!keep && actor) { actor.gameObject.SetActive(false); Destroy(actor.gameObject); }
                if (copy) Destroy(copy);
                spawning--;
                p.Busy = false;
            }
        }

        private void BeforeGuardLoot(Post p)
        {
            if (!IsReady || p.Dead) return;
            p.Dead = true;
            try
            {
                if (p.Station > 0)
                {
                    p.Casualty = p.Actor.transform.position;
                    Raise(p.Station);
                }
                if (p.March?.Id == "convoy") Intercept(p);
                if (p.Role == Role.Patrol && p.Number > 0 && rng.Next(4) == 0) GiveGuard(p, 64);
                if (p.Number == 24 && rng.Next(100) < 50) GiveGuard(p, BossRushItemIds.MoonwatchDamArmoryKey);
                if (p.Role == Role.Patrol && rng.Next(100) < 5) GiveGuard(p, BossRushItemIds.MoonwatchDutyArmband);
                if (p.Boss == null) return;
                int index = Array.IndexOf(MoonwatchCombatTuning.Bosses, p.Boss);
                if (index == 0)
                {
                    int id = BossRushItemIds.MoonwatchDamAccessCard;
                    if (TidegateInventory.Carries(player, id))
                    {
                        int pick = rng.Next(100);
                        id = PickGood(pick < 40 ? SkyIslandLootCategory.Gear : pick < 70 ? SkyIslandLootCategory.Weapon :
                            SkyIslandLootCategory.Valuable, rng.Next(100) < 70 ? 5 : 6, rng, new HashSet<int>());
                    }
                    GiveGuard(p, id);
                }
                if (index >= 0 && index < Awards.Length)
                    MoonwatchRuntimeModule.Visits.Award(index, rng.Next(100), () => GiveGuard(p, Awards[index]));
                else if (rng.Next(100) < 10)
                    GiveGuard(p, PickGood(SkyIslandLootCategory.General, 5, rng, new HashSet<int>()));
            }
            catch (Exception e) { Debug.LogWarning("[Moonwatch] " + e.Message); }
            finally { p.Unbind(); }
        }

        private static bool GiveGuard(Post p, int id)
        {
            if (id <= 0 || !p.Actor || !p.Actor.CharacterItem || !p.Actor.CharacterItem.Inventory ||
                !ItemAssetsCollection.GetPrefab(id)) return false;
            Item item = ItemAssetsCollection.InstantiateSync(id);
            if (!item) return false;
            try
            {
                return item.TypeID == id &&
                    InteractableLootboxInventoryHelper.TryAddExtraItem(p.Actor.CharacterItem.Inventory, item);
            }
            finally { if (item && !item.InInventory && item.PluggedIntoSlot == null) item.DestroyTree(); }
        }

        private void ReleaseRoster()
        {
            ReleaseCarriers();
            foreach (var p in posts)
            {
                p.Unbind();
                if (p.Alive) { p.Actor.gameObject.SetActive(false); Destroy(p.Actor.gameObject); }
            }
            if (watchListening) { AIMainBrain.OnSoundSpawned -= HearPost; watchListening = false; }
            if (herdOwner != null) herdOwner.EndCrossing();
            ReleaseVisitors();
            posts.Clear();
        }
    }
}
