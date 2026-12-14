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
            internal int Number;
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

            internal void Unbind()
            {
                if (Handler != null && Actor) Actor.BeforeCharacterSpawnLootOnDead -= Handler;
                Handler = null;
                if (Music && Boss != null) BossBgmCoordinator.ReleaseBossBgm(Boss.Music, Actor);
                Music = false;
            }
        }

        private readonly List<Post> posts = new List<Post>();
        private bool captainPresent, firstJourney, siege;
        private float rosterTimer, elapsed;
        private int spawning;
        private static readonly int[] Awards =
        {
            BossRushItemIds.MoonwatchBreakerBlade, BossRushItemIds.MoonwatchAshTreads,
            BossRushItemIds.MoonwatchBearTrap, BossRushItemIds.MoonwatchBambooBasket,
            BossRushItemIds.MoonwatchGuideBullhorn, BossRushItemIds.MoonwatchLunarGoggles
        };

        private void PrepareRoster()
        {
            captainPresent = rng.Next(100) < 60;
            foreach (string group in new [] { "guard", "boss" })
            {
                foreach (Transform mark in root.transform.Find("Markers/Spawn/" + group))
                {
                    if (fair && (mark.name == "field-100" || mark.name == "field-101" ||
                        mark.name == "field-102" || mark.name == "field-103")) continue;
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
                        post.Role = Role.Gang;
                    posts.Add(post);
                    BestiaryRuntimeModule.RegisterModGarrisonSlot(post.Home, -1);
                }
            }
            PrepareStreet();
            PrepareVisitors();
            PlanMarches();
        }

        private void TickRoster(float dt)
        {
            if (dt <= 0) return;
            elapsed += dt;
            if ((rosterTimer -= dt) > 0) return;
            rosterTimer = .25f;
            TickMarches();
            TickStreet();
            TickPens();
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
                    float priority = travel || p.Recalled || p.Siege ? -100 : distance;
                    if (priority < best) { best = priority; next = p; }
                    continue;
                }
                if (!p.Alive) { p.Dead = true; p.Unbind(); continue; }
                float d = Vector3.Distance(at, p.Actor.transform.position);
                if (p.AI) EnforceBoundary(p, at);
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
                bool mustWake = travel || p.Siege || engaged || p.Boss != null;
                bool sleep = !mustWake && (p.Region != region || d > (p.Sleeping ? 55 : 65));
                if (sleep != p.Sleeping)
                {
                    if (!sleep && active >= 12 && !mustWake) continue;
                    SetSleep(p, sleep);
                }
                if (p.Sleeping) continue;
                if (p.Region == region && d <= 65) active++;
                if (p.Boss?.Music != null && (p.Region == region && d < 35 && engaged) != p.Music)
                {
                    if (p.Music) { BossBgmCoordinator.ReleaseBossBgm(p.Boss.Music, p.Actor); p.Music = false; }
                    else p.Music = BossBgmCoordinator.AcquireBossBgm(p.Boss.Music, p.Actor);
                }
                if (travel && !engaged) Walk(p);
            }
            if (!siege && plant > 0 && cleared == plant) BeginSiege();
            if (next != null && spawning == 0 && (active < 12 || next.March != null || next.Siege))
                CreateGuard(next);
        }

        private static void SetSleep(Post post, bool sleep)
        {
            if (!post.Actor) return;
            if (!sleep) SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(post.Actor);
            post.Actor.gameObject.SetActive(!sleep);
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
                string preset = MoonwatchCombatTuning.Source(p.Boss, p.Role);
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
                    bool heavy = p.Role == Role.Plant || p.Role == Role.Escort || p.Role == Role.Warden;
                    EnemyOutfitKit.Equip(actor, "Helmat", heavy ? 43 : p.Role == Role.Patrol ? 138 : 1144);
                    EnemyOutfitKit.Equip(actor, "Armor", heavy ? 2 : p.Role == Role.Patrol ? 32 : 33);
                    if (heavy || p.Role == Role.Sentry) SkyIslandEnemyArmory.Arm(actor, SkyIslandEnemyTier.Scav);
                }
                if (p.Boss != null) MoonwatchModels.Dress(actor, p.Boss.Marker);
                p.Actor = actor;
                p.AI = ai;
                p.Handler = damage => { CountRescue(p, damage); BeforeGuardLoot(p); };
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
                if (p.March?.Id == "convoy") Intercept(p);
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
            foreach (var p in posts)
            {
                p.Unbind();
                if (p.Alive) { p.Actor.gameObject.SetActive(false); Destroy(p.Actor.gameObject); }
            }
            if (herdOwner != null) herdOwner.EndCrossing();
            ReleaseVisitors();
            posts.Clear();
        }
    }
}
