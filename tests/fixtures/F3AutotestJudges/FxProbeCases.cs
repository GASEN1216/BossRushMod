using BossRush;
using System.Collections.Generic;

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

        var observations = new List<F3AutotestAssertion> {
            new F3AutotestAssertion { Name = "greeting", Result = "PASS" }
        };
        Check(F3AutotestJudges.BestiaryRequiredProbes("news", observations, "greeting", "headline").Result == "FAIL",
            "a greeting cannot confirm an omitted headline");
        var headline = new F3AutotestAssertion { Name = "headline", Result = "SKIP", Reason = "issue_unavailable" };
        observations.Add(headline);
        observations.Add(new F3AutotestAssertion { Name = "headline_preview", Result = "PASS" });
        Check(F3AutotestJudges.BestiaryRequiredProbes("news", observations, "greeting", "headline").Result == "SKIP",
            "the greeting and preview cannot confirm a skipped live headline");
        headline.Result = "FAIL";
        Check(F3AutotestJudges.BestiaryRequiredProbes("news", observations, "greeting", "headline").Result == "FAIL",
            "a wrong headline still fails");
        headline.Result = "PASS";
        Check(F3AutotestJudges.BestiaryRequiredProbes("news", observations, "greeting", "headline").Result == "PASS",
            "each required observation has its own pass");

        var neighbors = new F3AutotestStepRecord { Result = "PASS", Class = "auto" };
        foreach (string name in new[] { "assert:officials_ge:3", "official:Cname_Scav", "official:Cname_Wolf", "official:MerchantName_Myst",
            "merchant_untouched", "merchant_shop_ui", "merchant_goods" })
            neighbors.Assertions.Add(new F3AutotestAssertion { Name = name, Result = "PASS" });
        var mushroom = new F3AutotestAssertion { Name = "official:Cname_Mushroom", Result = "SKIP", Reason = "not_observed_on_this_raid" };
        neighbors.Assertions.Add(mushroom);
        Check(F3AutotestJudges.BestiaryOfficialCoreResult(neighbors.Assertions).Result == "PASS",
            "official sample count and merchant receipts can be verified independently of a random mushroom");
        F3AutotestJudges.CompleteBestiaryEvidence(neighbors, 0);
        Check(neighbors.Result == "SKIP" && neighbors.Reason.Contains("not_observed_on_this_raid"),
            "the incomplete official step retains a machine-readable missing mushroom");
        neighbors.Assertions[3].Result = "SKIP";
        Check(F3AutotestJudges.BestiaryOfficialCoreResult(neighbors.Assertions).Result == "SKIP",
            "other observed residents cannot cover for a missing merchant");
        neighbors.Assertions[3].Result = "PASS";
        neighbors.Assertions.RemoveAt(5);
        Check(F3AutotestJudges.BestiaryOfficialCoreResult(neighbors.Assertions).Result == "FAIL",
            "a merchant identity cannot replace the check of the official shop UI");
    }
}
