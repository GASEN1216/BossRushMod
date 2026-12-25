using System;
using System.Collections.Generic;
using BossRush.Utils;
using Duckov.Utilities;
using ItemStatsSystem;
using Pathfinding;
using UnityEngine;
using Role = BossRush.MoonwatchCombatTuning.Role;
using Identity = BossRush.MoonwatchCombatTuning.Identity;
using Turf = BossRush.MoonwatchCombatTuning.Turf;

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
            internal Turf Turf;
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
        // 同时醒着的守备上限（头目不占名额）。官方 AI 重寻路在大群里会互相饿死，按实机帧时定，别随手再抬。
        private const int ActiveCap = 16;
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
            PrepareTurfs();
            PlanMarches();
            // 十位具名头目的行头整趟都要用：占一份引用，读条时读好，ReleaseRoster 还。
            BestiaryBodyAssets.Hold();
            chiefKitsHeld = true;
            MoonwatchChiefLook.Preload();
        }

        private bool chiefKitsHeld;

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
                        p.Boss != null || p.Turf != null ? distance - 18 : distance;
                    if (priority < best) { best = priority; next = p; }
                    continue;
                }
                if (!p.Alive)
                {
                    p.Dead = true;
                    p.Unbind();
                    if (p.Boss != null || p.Turf != null) map?.Invalidate();
                    continue;
                }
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
                    // 地盘头目跟普通守备一样远了就睡，醒来不占名额。
                    if (!sleep && active >= ActiveCap && !mustWake && p.Turf == null) continue;
                    SetSleep(p, sleep);
                }
                if (p.Sleeping) continue;
                if (p.Region == region && d <= 65) active++;
                if (p.Boss?.Music != null)
                    p.UpdateMusic(p.Region == region && engaged && p.AI.searchedEnemy == player.mainDamageReceiver, d, elapsed);
                if (travel && !engaged) Walk(p);
            }
            if (!siege && plant > 0 && cleared == plant && MoonwatchGuardRules.InsidePlant(region)) BeginSiege();
            if (next != null && spawning == 0 &&
                (active < ActiveCap || next.March != null || next.Siege || next.Boss != null || next.Turf != null))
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
                // 合龙班三位走自己的档案（数值参照、身份、专属装备与掉落、招式）；其余地盘头目是官方 Boss 原身份。
                var crew = p.Turf != null ? MoonwatchCrewRules.Find(p.Turf.Preset) : null;
                var source = GuardSource(p, crew);
                if (!source) throw new InvalidOperationException("底模缺失 " + p.Id);
                string preset = source.name;
                copy = Instantiate(source);
                copy.name = source.name + "(Clone) BossRush_Moonwatch_" + p.Id;
                MoonwatchCombatTuning.Tune(copy, source, crew != null ? SkyIslandCombatBalance.Find(crew.Boss.VanillaPresetId) : null,
                    p.Boss, p.Role, BestiaryData.OfficialPreset("EnemyPreset_Scav"), host.GetBossHealthMultiplier());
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
                if (crew != null && !MoonwatchCrewChief.TryApply(actor, crew, new SkyIslandBossContext
                    { Root = root.transform, GroundMask = GameplayDataSettings.Layers.groundLayerMask.value, Valid = () => IsReady && !p.Dead },
                    at => navigation != null && navigation.InSurge(p.Region, at)))
                    Debug.LogWarning("[Moonwatch] 合龙班档案装配失败，照常参战 " + p.Id);
                if (p.Boss == null && p.Turf == null && p.Role != Role.TaskForce)
                {
                    bool heavy = p.Role == Role.Plant || p.Role == Role.Escort || p.Role == Role.Warden || p.Role == Role.Observatory;
                    Uniform(actor, "Helmat", UniformHelmet(p, heavy));
                    Uniform(actor, "Armor", heavy ? 2 : p.Role == Role.Patrol ? 32 : 33);
                }
                SkyIslandEnemyArmory.Arm(actor, MoonwatchCombatTuning.Tier(p.Boss, p.Role));
                if (p.Boss != null)
                {
                    MoonwatchModels.Dress(actor, p.Boss.Marker);
                    MoonwatchChiefLook.Apply(actor, p.Boss.Marker);
                }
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
                StormSurgeMapBuff.OnModGarrison(actor, p.Boss?.BossId ?? (p.Turf != null ? MapBossIds.SkyIslandHead : null));
                RaidTierEnemyScaling.OnModGarrison(actor, p.Boss?.BossId ?? (p.Turf != null ? MapBossIds.SkyIslandHead : null));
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
            if (p.Boss != null || p.Turf != null) map?.Invalidate();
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
                if (p.Turf != null && rng.Next(100) < 10) GiveGuard(p, PickGood(SkyIslandLootCategory.General, 5, rng, new HashSet<int>()));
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

        // 地盘头目（MoonwatchCombatTuning.Turfs）：具名头目守着的片区不再刷；其余每片每趟一位，带几名手下。
        private void PrepareTurfs()
        {
            // 官方 Boss 池在读条时建好（一次资源查询，天空岛模块销毁时复位），出击中只按点位取。
            try { SkyIslandEnemySources.Bosses(); }
            catch (Exception e) { Debug.LogWarning("[Moonwatch] 官方 Boss 池不可用：" + e.Message); }
            foreach (Turf turf in MoonwatchCombatTuning.Turfs)
            {
                if (turf.Preset == null || turf.Holder != null && posts.Exists(p => p.Id == turf.Holder)) continue;
                // 地下各层同作者标记的岗位：读条时验不出落点就记表里的点（取自同层守卫标记旁），刷人时 TryLanding 再验。
                bool below = turf.Layer != "main";
                Vector3 home;
                if (!Spot(turf.Layer, turf.At, 0, out home) && !below) { Debug.LogWarning("[Moonwatch] 地盘头目找不到落点 " + turf.Id); continue; }
                var chief = new Post { Id = "turf_" + turf.Id, Region = turf.Layer, Role = Role.Turf, Turf = turf, Home = home };
                RegisterPost(chief);
                for (int i = 1; i <= turf.Escorts; i++)
                {
                    Vector3 spot;
                    if (!Spot(turf.Layer, home, i, out spot) && below) spot = home + new Vector3(i % 2 == 0 ? -1.6f : 1.6f, 0, 0);
                    else if (spot == home) continue;
                    RegisterPost(new Post { Id = chief.Id + "_" + i, Region = turf.Layer, Role = Role.Retinue, Home = spot });
                }
            }
        }

        // 和 AddWatch 同一个螺旋找落点：按层验地面与导航，离已有岗位 1.2 m 以上。
        private bool Spot(string layer, Vector3 at, int index, out Vector3 floor)
        {
            for (int j = 0; j < 16; j++)
            {
                float angle = index * 2.4f + j * .8f;
                Vector3 offset = index == 0 && j == 0 ? Vector3.zero :
                    new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (1.55f + .36f * (j / 2));
                if (!TryLanding(layer, at + offset, out floor)) continue;
                Vector3 found = floor;
                if (!posts.Exists(p => (found - p.Home).sqrMagnitude < 1.5f)) return true;
            }
            floor = at;
            return false;
        }

        // 底模：守备从官方 Boss 池按岗位固定抽一位（同天空岛小兵）；具名头目与行动队照旧；地盘头目用表里那位官方 Boss（合龙班用档案里的数值参照底模），
        // 资源里没有或不在 Boss 池口径内时按点位从池里抽一位顶上。全是缓存查表，不扫资源。
        private CharacterRandomPreset GuardSource(Post p, MoonwatchCrewRules.Profile crew)
        {
            if (p.Turf != null)
            {
                CharacterRandomPreset named = BestiaryData.OfficialPreset(crew != null ? crew.Boss.VanillaPresetId : p.Turf.Preset);
                return named && SkyIslandEnemySources.IsPoolBoss(named) ? named : SkyIslandEnemySources.ForMinion("MoonwatchTurf#" + p.Id);
            }
            if (p.Boss != null || p.Role == Role.TaskForce) return BestiaryData.OfficialPreset(MoonwatchCombatTuning.Source(p.Boss, p.Role));
            string seat = "Moonwatch#" + p.Id + new string('+', Redraws(p.Id));
            CharacterRandomPreset own = SkyIslandEnemySources.ForMinion(seat);
            // 手下和队员的编号是「领头_几」：抽到和领头同一位时换个号再抽，头目身边不站自己的双胞胎。
            int cut = p.Id.LastIndexOf('_');
            string leader = cut > 0 ? p.Id.Substring(0, cut) : null;
            Post lead = leader == null ? null : posts.Find(q => q.Id == leader);
            if (lead == null) return own;
            // 合龙班的领头要照档案找底模，地盘表里写的是班组代号，官方总表里没有。
            var crewLead = lead.Turf != null ? MoonwatchCrewRules.Find(lead.Turf.Preset) : null;
            return GuardSource(lead, crewLead) != own ? own : SkyIslandEnemySources.ForMinion(seat + "+");
        }

        // 官方有好几位 Boss 共用一张脸。离线按「身体 + 脸」把同队的、八米内的逐对比过，这 16 位原来和身边的人是双胞胎：
        // 编号后面多加几个「+」重抽，个数挑的是不再撞脸、打法一样（近战换近战、开枪换开枪）、血量抗性伤害都接近的。
        private static int Redraws(string id)
        {
            switch (id)
            {
                case "field-122": return 3;
                case "field-33": case "field-60_2": return 5;
                case "watch-20": case "watch-50": return 7;
                case "watch-51": return 8;
                case "turf_crest_east_2": return 9;
                case "field-144_3": return 12;
                case "watch-29": return 13;
                case "field-33_1": return 16;
                case "field-60_1": return 17;
                case "field-122_2": return 19;
                case "museum_1_0": return 20;
                case "turf_sw_tower_1": return 21;
                case "field-144_4": case "field-148_4": return 22;
                default: return 0;
            }
        }

        // 相邻的人一人一顶同档帽盔（2026-12-25）：以前补的全是 1144，俯视下来一屋子橙脑袋，底下换过的脸看不见。
        // 二级 2.0 / 2.2（锅只给灰场、猎户、老街帮、修理工和头目手下），三级 3.0 / 3.2；头灯是巡逻队夜里的记号，不轮换。
        private static readonly int[] YardHelmets = { 1144, 42, 1313, 59 }, PlantHelmets = { 43, 1145, 1314 };

        private int UniformHelmet(Post p, bool heavy)
        {
            if (p.Role == Role.Patrol) return 138;
            int seat = Mathf.Max(0, posts.IndexOf(p));
            if (heavy) return PlantHelmets[seat % PlantHelmets.Length];
            bool rough = p.Role == Role.Ash || p.Role == Role.Poacher || p.Role == Role.Gang || p.Role == Role.Repair || p.Role == Role.Retinue;
            return YardHelmets[seat % (rough ? YardHelmets.Length : YardHelmets.Length - 1)];
        }

        // 岗位制服只补空槽或换掉更差的：底模是官方 Boss，原装常比制服好，不往下换。
        private static void Uniform(CharacterMainControl actor, string slotName, int typeId)
        {
            ItemStatsSystem.Items.Slot slot = SkyIslandBossForge.FindSlot(actor.CharacterItem, slotName);
            Item uniform = ItemAssetsCollection.GetPrefab(typeId);
            if (slot == null || !uniform || slot.Content && slot.Content.Quality >= uniform.Quality) return;
            try { EnemyOutfitKit.Equip(actor, slotName, typeId); }
            catch (Exception e) { ModBehaviour.DevLog("[Moonwatch] 岗位制服没换上，穿原装参战：" + e.Message); }
        }

        // M 图头目标记（MoonwatchMap 调）：具名头目、卫队长与地盘头目各一枚，钉在各自地盘上，只在所在那一层显示；倒下就撤。
        internal void MarkBosses(string layer, Action<string, Vector3, string> mark)
        {
            foreach (Post p in posts)
            {
                if (p.Dead || p.Boss == null && p.Turf == null) continue;
                if (p.Region == "main" ? layer != "main" && layer != p.Surface : layer != p.Region) continue;
                string name = p.Boss != null ? p.Boss.Name : p.Actor && p.Actor.characterPreset ? p.Actor.characterPreset.DisplayName :
                    MoonwatchCombatTuning.TurfName(p.Turf);
                mark("boss_" + p.Id, p.Home, name);
            }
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
            if (chiefKitsHeld) { chiefKitsHeld = false; BestiaryBodyAssets.Release(); }
        }
    }
}
