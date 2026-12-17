#if BOSSRUSH_DEV
namespace BossRush
{
    internal static class MoonwatchDrillJudges
    {
        #region 纯判据
        internal static bool Exits(int exits, int origins, bool paired, out string metrics, out string reason)
        {
            metrics = "exits=" + exits + " origins=" + origins + " paired=" + paired;
            bool ok = exits == 10 && origins == 8 && paired &&
                MoonwatchExitRules.Basket(20) && !MoonwatchExitRules.Basket(20.01f) &&
                !MoonwatchExitRules.Ferry(true, true, false, "base", 2999) &&
                !MoonwatchExitRules.Ferry(true, false, false, "warning", 3000) &&
                MoonwatchExitRules.Ferry(true, false, true, "warning", 3000) &&
                !MoonwatchExitRules.Ferry(true, false, true, "peak", 3000);
            reason = ok ? "" : "exit_condition";
            return ok;
        }

        internal static bool Zone(int chiefs, int patrols, bool bound, out string metrics, out string reason)
        {
            metrics = "boss=" + chiefs + " patrols=" + patrols + " bound=" + bound;
            bool ok = chiefs == 3 && patrols > 0 && bound;
            reason = ok ? "" : "missing_field_binding";
            return ok;
        }
        internal static bool Pressure(int main, int peak, int dry, int high, int restoredMain, int restoredCave,
            out string metrics, out string reason)
        {
            metrics = "main=" + main + "/" + peak + "/" + restoredMain +
                " tunnel=" + dry + "/" + high + "/" + restoredCave;
            bool ok = peak > 0 && main > peak && high > 0 && dry > high &&
                restoredMain == main && restoredCave == dry;
            reason = ok ? "" : "water_graph";
            return ok;
        }

        internal static bool Routes(int total, int planned, int found, bool throttled,
            out string metrics, out string reason)
        {
            metrics = "paths=" + total + " anchors=" + found + "/" + planned + " throttle=" + throttled;
            bool ok = total == 11 && planned >= total * 2 && planned == found && throttled;
            reason = ok ? "" : "route_anchor";
            return ok;
        }

        internal static bool Clocks(int ordinary, int flood, int convoy, int moon, int alarms, bool stopped,
            bool landing, bool refill, out string metrics, out string reason)
        {
            metrics = "events=" + ordinary + "/" + flood + "/" + convoy + "/" + moon +
                " signals=" + alarms + " stopped=" + stopped + " landed=" + landing + " refill=" + refill;
            bool ok = ordinary == 36 && flood == 24 && convoy == 20 && moon == 20 && alarms == 8 &&
                stopped && landing && refill;
            reason = ok ? "" : "trip_timers";
            return ok;
        }
        #endregion
    }
}
#endif
