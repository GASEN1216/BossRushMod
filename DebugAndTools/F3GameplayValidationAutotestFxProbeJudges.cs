#if BOSSRUSH_DEV
using System;
using System.Collections.Generic;

namespace BossRush
{
    internal static partial class F3AutotestJudges
    {
        internal const string OwnerReviewPending = "owner_review_pending";

        // 独立按钮和测试台共用。所有声明的取证帧都必须落盘；只有明确要求看图的步骤等待目检。
        internal static void CompleteBestiaryEvidence(F3AutotestStepRecord step, int written)
        {
            int expected = 0, prompts = 0, accepted = 0;
            foreach (string action in step.Actions)
            {
                string verb = VerbOf(action);
                if (verb == "fxb1_fx" || verb == "fxb1_fall") expected++; // 上升、收尾各由动词内部取一帧。
                if (verb == "shot") expected++;
                else if (verb == "burst")
                {
                    string[] args = ArgsOf(action);
                    int frames;
                    if (args.Length < 3 || !int.TryParse(args[2], out frames)) frames = 3;
                    expected += System.Math.Max(1, System.Math.Min(12, frames));
                }
                if (verb == "shot" || verb == "burst") prompts++;
            }
            F3AutotestAssertion skipped = null, interrupted = null;
            bool rejected = false, automaticPass = false;
            foreach (F3AutotestAssertion assertion in step.Assertions)
            {
                if (assertion.Name == "step_interrupted" && assertion.Result == "SKIP") interrupted = assertion;
                if (assertion.Name == "eyes")
                {
                    if (assertion.Result == "PASS") accepted++;
                    if (assertion.Result == "FAIL") rejected = true;
                }
                else if (assertion.Result == "SKIP" && skipped == null) skipped = assertion;
                else if (assertion.Result == "PASS") automaticPass = true;
            }
            bool missing = expected > 0 ? !FxReviewReady(expected, written) : written != 0;
            if (step.Class == "shot")
                step.VisualReview = missing ? "MISSING" : rejected ? "REJECTED" :
                    accepted < prompts || prompts == 0 ? "PENDING" : "CONFIRMED";
            if (step.Result == "FAIL") return;
            if (interrupted != null)
            {
                step.Result = "SKIP";
                step.Reason = interrupted.Name + ":" + interrupted.Reason;
            }
            else if (missing)
            {
                step.Result = "FAIL";
                step.Reason = "missing_capture:" + written + "/" + expected;
            }
            else if (skipped != null)
            {
                step.Result = "SKIP";
                step.Reason = skipped.Name + ":" + skipped.Reason;
            }
            else if (step.Class == "auto" && !automaticPass)
            {
                step.Result = "SKIP";
                step.Reason = "no_automatic_assertion";
            }
            else if (step.VisualReview == "PENDING")
            {
                step.Result = "SKIP";
                step.Reason = OwnerReviewPending;
            }
        }

        internal static bool BestiaryInFrame(float x, float y, float depth, float near, float far)
        {
            return depth > near && depth < far && x >= 0.08f && x <= 0.92f && y >= 0.10f && y <= 0.90f;
        }

        internal static bool BestiaryContinuousView(bool visible, float now, ref float visibleSince, out float seconds)
        {
            if (!visible) visibleSince = -1f;
            else if (visibleSince < 0f) visibleSince = now;
            seconds = visibleSince < 0f ? 0f : now - visibleSince;
            return seconds >= 0.8f;
        }

        internal static bool BestiaryOfficialSeen(System.Collections.Generic.HashSet<string> liveKeys, string required)
        {
            return liveKeys.Contains(required) || (required == "Cname_Scav" && liveKeys.Contains("Cname_ScavRage"));
        }

        internal static F3AutotestAssertion BestiaryOfficialCoreResult(IList<F3AutotestAssertion> assertions)
        {
            const string label = "official:core";
            F3AutotestAssertion residents = BestiaryRequiredProbes(label, assertions,
                "assert:officials_ge:3", "official:Cname_Scav", "official:Cname_Wolf", "official:MerchantName_Myst");
            if (residents.Result != "PASS") return residents;
            return BestiaryRequiredProbes(label, assertions, "merchant_untouched", "merchant_shop_ui", "merchant_goods");
        }

        internal static float BestiarySpawnFrameLimit(float baselineP95)
        {
            return System.Math.Min(200f, System.Math.Max(50f, 2f * baselineP95));
        }

        internal static bool BestiaryGreetingIssue(int currentIssue, int flipDay)
        {
            return flipDay >= 1 && currentIssue >= flipDay && currentIssue - flipDay <= 1;
        }

        internal static bool BestiaryHeadlineIssue(int currentIssue, int flipDay, bool hasYesterday)
        {
            return hasYesterday && flipDay >= 1 && currentIssue > flipDay && currentIssue - flipDay == 1;
        }

        internal static F3AutotestAssertion BestiaryRequiredProbes(string label,
            IList<F3AutotestAssertion> assertions, params string[] expected)
        {
            string incomplete = null;
            foreach (string name in expected)
            {
                F3AutotestAssertion observed = null;
                foreach (F3AutotestAssertion assertion in assertions)
                {
                    if (!string.Equals(assertion.Name, name, StringComparison.Ordinal)) continue;
                    if (observed == null || assertion.Result == "FAIL") observed = assertion;
                }
                if (observed == null || observed.Result == "FAIL")
                    return new F3AutotestAssertion { Name = label, Result = "FAIL", Reason = observed == null ? "required_probe_missing" : "required_probe_failed", Metrics = name };
                if (observed.Result != "PASS" && incomplete == null) incomplete = name + ":" + observed.Reason;
            }
            return new F3AutotestAssertion { Name = label, Result = incomplete == null ? "PASS" : "SKIP",
                Reason = incomplete == null ? null : "required_probe_incomplete",
                Metrics = incomplete ?? "checks=" + expected.Length };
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
