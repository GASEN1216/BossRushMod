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
        #endregion
    }
}
#endif
