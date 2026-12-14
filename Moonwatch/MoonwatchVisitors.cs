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
            string[] day = Pool(config, "day", new [] { "GroundZero", "Warehouse", "LastShift", "Farm", "Tidegate" });
            string[] night = Pool(config, "night", new [] { "JLab", "TestArea37", "StormZone", "SkyIsland" });
            int seed = unchecked(SavesSystem.CurrentSlot * 1000003 + BestiaryLedger.CurrentDay());
            var random = new System.Random(seed);
            int pick = random.Next(day.Length);
            int other = (pick + 1 + random.Next(day.Length - 1)) % day.Length;
            string first = day[pick], second = day[other], late = night[random.Next(night.Length)];
            visitorMap = new BestiaryBiome
            {
                Id = "Moonwatch", Scene = MoonwatchRaidScene.SceneId, NameCN = "望月川", NameEN = "Moonwatch Vale",
                Tier = config?.GetInt("tier", 3) ?? 3, AliveCap = ambient?.GetInt("aliveCap", 6) ?? 6,
                NearbyHostileCap = ambient?.GetInt("nearbyHostileCap", 10) ?? 10, SpawnInterval = 30, FirstDelay = 20,
                RingMin = 14, RingMax = 55, RecallDistance = 95, LootBudget = 12, SurgeLootBudget = 15,
                SurgeAliveBonus = ambient?.GetInt("surgeAliveBonus", 2) ?? 2
            };
            visitorCatalog.Visitors.Clear();
            foreach (var f in visitorCatalog.Families)
            {
                if (f.Biome != first && f.Biome != second && f.Biome != late) continue;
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
            return HerdActive && crossing.Contains(character);
        }

        internal void EndCrossing()
        {
            crossing.Clear();
            HerdActive = false;
        }

        internal int PickHerd(System.Random random)
        {
            var candidates = new List<int>();
            for (int i = 0; i < families.Count; i++)
                if (families[i].Slot == BestiarySlot.Common && families[i].Team == "wolf" &&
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
