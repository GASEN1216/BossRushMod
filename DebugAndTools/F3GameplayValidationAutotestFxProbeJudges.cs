#if BOSSRUSH_DEV
namespace BossRush
{
    internal static partial class F3AutotestJudges
    {
        internal static bool BestiaryGreetingIssue(int currentIssue, int flipDay)
        {
            return flipDay >= 1 && currentIssue >= flipDay && currentIssue - flipDay <= 1;
        }

        internal static bool BestiaryHeadlineIssue(int currentIssue, int flipDay, bool hasYesterday)
        {
            return hasYesterday && flipDay >= 1 && currentIssue > flipDay && currentIssue - flipDay == 1;
        }

        internal static bool FxReviewReady(int expected, int written)
        {
            return expected > 0 && written == expected;
        }

        /// <summary>同一帧直接产生的组件与预算；可见程度、色相和白闪由截图验收。</summary>
        internal static string FxSpawnIssue(int bursts, int lines, int particles, int lights, int handDrawn, double spawnMs,
            int maxParticles, int maxLights, double maxMs, bool procedural)
        {
            if (procedural ? lines == 0 : bursts == 0) return "fx_no_emitter";
            if (particles > maxParticles) return "fx_over_particle_budget";
            if (lights > maxLights) return "fx_over_light_budget";
            if (!procedural && handDrawn == 0) return "fx_no_hand_drawn_texture";
            if (spawnMs > maxMs) return "fx_spawn_over_frame_budget";
            return null;
        }
    }
}
#endif
