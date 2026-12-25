using System;
using Duckov.Weathers;

namespace BossRush
{
    internal static class MoonwatchNews
    {
        internal static bool Late
        {
            get
            {
                var weather = WeatherManager.GetWeather();
                return SkyIslandNight.IsNight(SkyIslandLighting.ClockHours()) ||
                    weather == Weather.Stormy_I || weather == Weather.Stormy_II;
            }
        }

        internal static string[] Tracks()
        {
            switch (MoonwatchSession.PreviewBiome())
            {
                case "Warehouse": return MoonwatchText.Pair("AR-06");
                case "LastShift": return MoonwatchText.Pair("AR-07");
                case "Farm": return MoonwatchText.Pair("AR-08");
                case "Tidegate": return MoonwatchText.Pair("AR-09");
                default: return MoonwatchText.Pair("AR-05");
            }
        }

        internal static string TryNpcLine(string npcId)
        {
            var visits = MoonwatchRuntimeModule.Visits;
            if (visits == null || !MoonwatchRaidScene.Enabled) return null;
            try
            {
                if (!MoonwatchEntry.Unlocked || UnityEngine.Random.value >= .2f) return null;
                int i = UnityEngine.Random.Range(0, 2);
                if (npcId == BestiaryNews.CourierNpcId) i = visits.First ? 1 : i + 2;
                else if (npcId == GoblinAffinityConfig.NPC_ID) i += 4;
                else if (npcId == NurseAffinityConfig.NPC_ID) i += 6;
                else if (npcId == "tidegate_zhabo") i += 8;
                else if (npcId == BestiaryNews.BellkeeperNpcId) i = 10;
                else if (npcId == "sky_qinghe") i = 11;
                else if (npcId == "sky_weibai") i = 12;
                else if (npcId == "sky_fuzhou") i = 13;
                else if (npcId == "sky_miantai") i = 14;
                else if (npcId == "sky_zheling") i = 15;
                else return null;
                return MoonwatchText.Line("NW-" + i.ToString("00"));
            }
            catch (Exception) { return null; }
        }
    }
}
