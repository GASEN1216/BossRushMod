using BossRush;

internal static partial class Program
{
    private static void FxProbeCases()
    {
        Check(F3AutotestJudges.FxSpawnIssue(0, 0, 0, 0, 0, 0.1, 12, 1, 2.0, false) == "fx_no_emitter",
            "a changing background cannot make a missing effect pass");
        Check(F3AutotestJudges.FxSpawnIssue(1, 0, 12, 1, 0, 0.1, 12, 1, 2.0, false) == "fx_no_hand_drawn_texture",
            "a procedural fallback cannot satisfy the atlas requirement");
        Check(F3AutotestJudges.FxSpawnIssue(1, 0, 12, 1, 1, 0.1, 12, 1, 2.0, false) == null,
            "a new hand-drawn burst within budget passes the component check");
        Check(F3AutotestJudges.FxSpawnIssue(0, 1, 0, 1, 0, 0.1, 2, 1, 2.0, true) == null,
            "a procedural beam requires its own real line rather than a particle");
        Check(F3AutotestJudges.FxSpawnIssue(1, 0, 13, 1, 1, 0.1, 12, 1, 2.0, false) == "fx_over_particle_budget",
            "over-budget particles fail");
        Check(F3AutotestJudges.FxSpawnIssue(1, 0, 12, 2, 1, 0.1, 12, 1, 2.0, false) == "fx_over_light_budget",
            "over-budget lights fail");
        Check(F3AutotestJudges.FxSpawnIssue(1, 0, 12, 1, 1, 2.1, 12, 1, 2.0, false) == "fx_spawn_over_frame_budget",
            "over-budget synchronous creation fails");
        Check(F3AutotestJudges.FxReviewReady(3, 3), "all screenshot phases are available for review");
        Check(!F3AutotestJudges.FxReviewReady(3, 2) && !F3AutotestJudges.FxReviewReady(3, 0),
            "component checks cannot replace any missing screenshot");
        Check(F3AutotestJudges.BestiaryGreetingIssue(9, 9), "greetings are eligible on the flip day");
        Check(F3AutotestJudges.BestiaryGreetingIssue(10, 9), "the next issue still permits greetings");
        Check(!F3AutotestJudges.BestiaryGreetingIssue(11, 9), "expired greetings cannot pass as fresh");
        Check(!F3AutotestJudges.BestiaryHeadlineIssue(9, 9, true), "today's issue covers the preceding day");
        Check(F3AutotestJudges.BestiaryHeadlineIssue(10, 9, true), "only the next issue covers the flip");
        Check(!F3AutotestJudges.BestiaryHeadlineIssue(10, 9, false), "no article without a preceding issue");
        Check(!F3AutotestJudges.BestiaryHeadlineIssue(11, 9, true), "a later issue cannot be judged against old news");
    }
}
