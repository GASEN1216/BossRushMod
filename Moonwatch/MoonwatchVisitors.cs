using System;
using System.Collections.Generic;
using Saves;
using UnityEngine;
using Duckov.Weathers;
using Pathfinding;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private BestiaryCatalogData visitorCatalog;
        private BestiaryBiome visitorMap;

        private static string[] Pool(BossRushJsonValue config, string key, string[] fallback)
        {
            var values = config?.GetArray(key);
            if (values == null || values.Count < 2) return fallback;
            return values.ConvertAll(v => v.AsString("")).ToArray();
        }

        internal static string PreviewBiome()
        {
            string[] pool = Pool(BestiaryData.Catalog?.VisitorConfig, "day",
                new[] { "GroundZero", "Warehouse", "LastShift", "Farm", "Tidegate" });
            int seed = unchecked(SavesSystem.CurrentSlot * 1000003 + BestiaryLedger.CurrentDay());
            return pool[new System.Random(seed).Next(pool.Length)];
        }

        private void PrepareVisitors()
        {
            visitorCatalog = BestiaryData.Catalog;
            if (visitorCatalog == null) return;
            var config = visitorCatalog.VisitorConfig;
            var ambient = config?.GetObject("ambient");
            var habitat = config?.GetObject("habitat");
            string[] day = Pool(config, "day", new [] { "GroundZero", "Warehouse", "LastShift", "Farm", "Tidegate" });
            string[] night = Pool(config, "night", new [] { "JLab", "TestArea37", "StormZone", "SkyIsland" });
            int seed = unchecked(SavesSystem.CurrentSlot * 1000003 + BestiaryLedger.CurrentDay());
            var random = new System.Random(seed);
            int pick = random.Next(day.Length);
            int other = (pick + 1 + random.Next(day.Length - 1)) % day.Length;
            string first = day[pick], second = day[other], late = night[random.Next(night.Length)];
#if BOSSRUSH_DEV
            if (devBiome != null)
            {
                if (Array.IndexOf(night, devBiome) >= 0) late = devBiome;
                else if (Array.IndexOf(day, devBiome) >= 0)
                {
                    if (second == devBiome) second = first;
                    first = devBiome;
                }
            }
#endif
            visitorMap = new BestiaryBiome
            {
                Id = "Moonwatch", Scene = MoonwatchRaidScene.SceneId, NameCN = "望月川", NameEN = "Moonwatch Vale",
                Tier = config?.GetInt("tier", 3) ?? 3, AliveCap = ambient?.GetInt("aliveCap", 6) ?? 6,
                NearbyHostileCap = ambient?.GetInt("nearbyHostileCap", 10) ?? 10, FirstDelay = 20,
                RingMin = 14, RingMax = 55, RecallDistance = 95, LootBudget = 999, SurgeLootBudget = 999,
                SurgeAliveBonus = ambient?.GetInt("surgeAliveBonus", 2) ?? 2,
                // 2026-12-19 改固定栖息地：从出没点里挑几处窝（每只都掉箱，掉落预算 999 即不限）。
                HabitatCount = habitat?.GetInt("count", 5) ?? 5, HabitatSizeMin = habitat?.GetInt("sizeMin", 3) ?? 3,
                HabitatSizeMax = habitat?.GetInt("sizeMax", 4) ?? 4, HabitatRadius = habitat?.GetFloat("radius", 8f) ?? 8f
            };
            visitorCatalog.Visitors.Clear();
            foreach (var f in visitorCatalog.Families)
            {
                if (f.Biome != first && f.Biome != second && f.Biome != late)
                {
                    // 兽栏独立抽取各档动物。未入选今日访客池的家族权重为零，不能参与环带刷怪和过坝。
                    if (BestiaryRaid.PenFamily(f.Id))
                    {
                        var captive = f.Visit(0, 0);
                        captive.Weight = 0;
                        visitorCatalog.Visitors.Add(captive);
                    }
                    continue;
                }
                if (f.Slot == BestiarySlot.Lair || f.Slot == BestiarySlot.Event || f.Slot == BestiarySlot.Mimic) continue;
                visitorCatalog.Visitors.Add(f.Visit(config?.GetFloat("rareFactor", .5f) ?? .5f, config?.GetFloat("eliteFactor", .5f) ?? .5f,
                    f.Biome == first ? (bool?)null : f.Biome == late));
            }
            foreach (Transform pin in root.transform.Find("Markers/Spawn/visitor"))
            {
                var v = pin.position;
                visitorMap.Haunts.Add(new BestiaryHauntSite { Id = pin.name, X = v.x, Y = v.y, Z = v.z });
            }
            if (visitorCatalog.Visitors.Count == 0 || !visitorMap.UsesHaunts)
                throw new InvalidOperationException("望月川访客池或访客点为空");
            visitorCatalog.Visiting = visitorMap;
            ModBehaviour.DevLog("[Moonwatch] visitors=" + first + "/" + second + "/" + late + " sites=" + visitorMap.Haunts.Count);
        }

        private void ReleaseVisitors()
        {
            if (visitorCatalog != null && visitorCatalog.Visiting == visitorMap)
            {
                visitorCatalog.Visiting = null;
                visitorCatalog.Visitors.Clear();
            }
            visitorCatalog = null;
            visitorMap = null;
        }
    }

    // 过坝仍由百兽志的 Spawn 接管出生、词条、掉落、图鉴和同屏名额。
    internal sealed partial class BestiaryRaid
    {
        private readonly HashSet<CharacterMainControl> crossing = new HashSet<CharacterMainControl>();
        internal bool HerdActive { get; set; }

        private bool IsMarchingVisitor(CharacterMainControl character)
        {
            return rescues.Contains(character) || HerdActive && crossing.Contains(character);
        }

        internal void EndCrossing()
        {
            crossing.Clear();
            HerdActive = false;
        }

        private readonly HashSet<CharacterMainControl> rescues = new HashSet<CharacterMainControl>();

        internal static bool PenFamily(string id)
        {
            switch (id)
            {
                case "gz_grass_pup":
                case "fm_herd_wolf":
                case "ls_boxcar_bear":
                case "tg_tide_hound":
                case "ta_white_bear":
                case "sz_storm_hound":
                case "si_mist_sparrows": return true;
                default: return false;
            }
        }

        internal bool ReleasePen(bool high, Vector3 at, System.Random random, Func<bool> belongs,
            Action<CharacterMainControl> adopt, Action<bool> complete)
        {
            if (inFlight != 0 || disposed || frozen || !belongs()) return false;
            int pick = -1, count = 0;
            for (int i = 0; i < families.Count; i++)
            {
                var f = families[i];
                if (!PenFamily(f.Id) || f.Team != "wolf" || f.Slot != BestiarySlot.Common) continue;
                var origin = BestiaryData.Catalog.Biomes.Find(b => b.Id == f.Biome);
                if (origin != null && (origin.Tier > 3) == high && random.Next(++count) == 0) pick = i;
            }
            if (pick < 0) return false;
            // 开笼时主角就在栏门口。沿用百兽志名额、生成与回收，仅定点放兽不走野外环带距离。
            Spawn(pick, PickSource(pick), at, -1, Vector3.forward, null, 0, minimumDistance: 0,
                completed: complete, stillRequested: belongs, onAdopted: actor =>
                {
                    rescues.Add(actor);
                    adopt(actor);
                });
            return true;
        }

        internal void ReturnToWoods(CharacterMainControl actor)
        {
            rescues.Remove(actor);
            if (disposed || !actor) return;
            for (int i = live.Count - 1; i >= 0; i--)
                if (live[i].Member != null && live[i].Member.Character == actor && live[i].Member.Alive)
                {
                    Recall(i, live[i]);
                    return;
                }
        }

        internal int PickHerd(System.Random random)
        {
            var candidates = new List<int>();
            for (int i = 0; i < families.Count; i++)
                if (families[i].Weight > 0 && families[i].Slot == BestiarySlot.Common && families[i].Team == "wolf" &&
                    BestiaryRules.Eligible(families[i], new BestiaryPickContext
                    { Room = 1, AtNight = AtNight(), Weather = CurrentWeather() }, false)) candidates.Add(i);
            return candidates.Count > 0 ? candidates[random.Next(candidates.Count)] : -1;
        }

        internal bool SendHerd(int family, Vector3 at, Action<CharacterMainControl> accept, Func<bool> valid)
        {
            if (family < 0 || !HerdActive || inFlight > 0 || live.Count >= 6 || !valid()) return false;
            Spawn(family, PickSource(family), at, -1, Vector3.forward, null, 0,
                stillRequested: valid, onAdopted: c => { crossing.Add(c); accept(c); });
            return true;
        }
    }
}
