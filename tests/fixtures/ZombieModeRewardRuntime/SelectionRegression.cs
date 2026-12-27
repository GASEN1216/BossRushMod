using System;
using BossRush;
using Phase = BossRush.ZombieModeCombatPhase;
using Card = BossRush.ZombieModeRewardType;

internal static class SelectionRegression
{
    private const int RunId = 7;

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    // Restrict the inputs to the real catalog without substituting its roll or eligibility rules.
    internal static void Only(ZombieModeRunState state, params Card[] available)
    {
        state.BannedRewardTypes.Clear();
        foreach (Card card in Enum.GetValues(typeof(Card)))
            if (Array.IndexOf(available, card) < 0) state.BannedRewardTypes.Add(card);
    }

    private static void Closed(ZombieModeRunState state, ZombieModeRuntimeModule module, Phase expected)
    {
        Check(state.CombatPhase == expected && state.CurrentRewardNode == null && !module.RewardOpen &&
            module.EmptyScreens == 0 && module.CloseCount == 1 &&
            state.FreeRefreshesRemainingCurrentNode == 0 && state.PaidRefreshIndexCurrentNode == 0,
            "selection must close once without displaying an empty page, then enter " + expected);
    }

    private static void BossSequence()
    {
        var state = new ZombieModeRunState { RunId = RunId, CurrentWave = 10, PendingMilestoneRewardWave = 10,
            BonusSurgePicksPending = 56, StarterLoadout = ZombieModeStarterLoadout.Engineer };
        // Select real stackable upgrades only. The fixture does not install player attribute modifiers.
        foreach (Card card in Enum.GetValues(typeof(Card)))
            if (ZombieModeRuntimeModule.GetZombieModeRewardCategory(card) == ZombieModeRewardCategory.Attribute)
                state.BannedRewardTypes.Add(card);
        var module = new ZombieModeRuntimeModule(state);
        module.ShowZombieModeRewardSelection(RunId, true);
        var node = state.CurrentRewardNode;
        Check(node.RemainingSelections == 59 && state.BonusSurgePicksPending == 0 && state.PendingMilestoneRewardWave == 0,
            "56 overcharges, a milestone and two boss choices enter the node exactly once");
        module.ShowZombieModeRewardSelection(RunId, true, true);
        for (int remaining = 59; remaining >= 1; --remaining)
        {
            Check(state.CurrentRewardNode == node && node.RemainingSelections == remaining &&
                node.Options.Count > 0 && node.Options.Count <= 4 && module.RewardOpen,
                "boss selection must make progress at " + remaining);
            module.SelectZombieModeReward(RunId, node.Options[0]);
        }
        Closed(state, module, Phase.ExtractionOpportunity);
        Check(module.AppliedRewards == 59, "all eligible upgrades must remain selectable");
        module.RemoveZombieModeOptionRuntimeEffects();
    }

    private static void LastUpgrade()
    {
        var state = new ZombieModeRunState { RunId = RunId, CurrentWave = 10, BonusSurgePicksPending = 56 };
        var module = new ZombieModeRuntimeModule(state);
        Only(state, Card.ProjectileBurn, Card.AttributeDamageReduction, Card.Heal);
        state.OptionRuntime.ProjectileBurnStacks = 2;
        state.AttributeBonuses[module.GetZombieModeAttributeKey(Card.AttributeDamageReduction)] = -0.4f;
        module.ShowZombieModeRewardSelection(RunId, true);
        var node = state.CurrentRewardNode;
        Check(node.RemainingSelections == 58 && node.Options.Count == 1 && node.Options[0] == Card.ProjectileBurn,
            "a capped negative attribute must not displace the last stackable upgrade");
        module.SelectZombieModeReward(RunId, Card.ProjectileBurn);
        Check(state.OptionRuntime.ProjectileBurnStacks == 3 && node.RemainingSelections == 1 &&
            node.Options.Count == 1 && node.Options[0] == Card.Heal && module.OpenCount == 2,
            "exhausted bonus pool must jump straight to the regular boss pick");
        module.SelectZombieModeReward(RunId, Card.Heal);
        Closed(state, module, Phase.ExtractionOpportunity);
        Check(module.AppliedRewards == 2, "skipped unavailable picks must not award anything");
    }

    private static void EmptyPools()
    {
        var starter = new ZombieModeRunState { RunId = RunId, StarterFreePickPending = true };
        Only(starter, Card.Heal);
        var module = new ZombieModeRuntimeModule(starter);
        module.ShowZombieModeStarterFreePick(RunId);
        Closed(starter, module, Phase.InitialPreparation);
        Check(!starter.StarterFreePickPending && module.OpenCount == 0, "empty opening pick must unblock initial preparation");

        foreach (bool boss in new[] { false, true })
        {
            var state = new ZombieModeRunState { RunId = RunId, CurrentWave = boss ? 10 : 3, BonusSurgePicksPending = 56 };
            Only(state, Card.ContractGearDeal); // Valid catalog entry, insufficient purification points.
            module = new ZombieModeRuntimeModule(state);
            module.ShowZombieModeRewardSelection(RunId, boss);
            Closed(state, module, boss ? Phase.ExtractionOpportunity : Phase.Preparation);
            Check(module.OpenCount == 0 && module.AppliedRewards == 0, "a fully filtered pool must not open or grant rewards");
        }
    }

    private static void BanAndRefresh()
    {
        var state = new ZombieModeRunState { RunId = RunId, CurrentWave = 10, RemainingBansThisRun = 1 };
        Only(state, Card.MutatorBulletTime, Card.Heal);
        var module = new ZombieModeRuntimeModule(state);
        module.ShowZombieModeRewardSelection(RunId, true);
        Check(ZombieModeRuntimeModule.TryBanRewardOption(RunId, Card.MutatorBulletTime) &&
            state.RemainingBansThisRun == 0 && state.CurrentRewardNode.RemainingSelections == 1 &&
            state.CurrentRewardNode.Options.Count == 1 && state.CurrentRewardNode.Options[0] == Card.Heal,
            "banning the last upgrade must retain the regular boss pick");
        module.SkipZombieModeRewardSelection(RunId);
        Closed(state, module, Phase.ExtractionOpportunity);

        state = new ZombieModeRunState { RunId = RunId, CurrentWave = 3, BonusSurgePicksPending = 56 };
        Only(state, Card.Heal);
        module = new ZombieModeRuntimeModule(state);
        module.ShowZombieModeRewardSelection(RunId, false);
        module.RefreshZombieModeRewardSelection(RunId, true);
        Check(state.CurrentRewardNode.RemainingSelections == 57 && state.PaidRefreshIndexCurrentNode == 1 &&
            state.CorruptionLevel > 0, "paid refresh advances corruption, not the pick count");
        state.BannedRewardTypes.Add(Card.Heal);
        module.RefreshZombieModeRewardSelection(RunId, false);
        Closed(state, module, Phase.Preparation);
        Check(module.OpenCount == 2, "refresh cannot reopen a fully filtered page");
    }

    private static void SkipAndRetry(bool failRebuild)
    {
        var state = new ZombieModeRunState { RunId = RunId, CurrentWave = 3, BonusSurgePicksPending = 56 };
        Only(state, Card.TempCourierNpc, Card.Heal);
        var module = new ZombieModeRuntimeModule(state);
        module.ShowZombieModeRewardSelection(RunId, false);
        module.SkipZombieModeRewardSelection(RunId + 1);
        module.RewardDeliveryFailed = true;
        module.SelectZombieModeReward(RunId, Card.TempCourierNpc);
        Check(module.RewardOpen && state.CurrentRewardNode.RemainingSelections == 57 &&
            module.AppliedRewards == 0 && state.CurrentRewardNode.PendingTemporaryNpcRewards.Count == 0,
            "stale skip and failed delivery cannot consume a choice or schedule an NPC");
        module.RewardDeliveryFailed = false;
        module.ThrowOnPresentation = failRebuild;
        module.SelectZombieModeReward(RunId, Card.TempCourierNpc);
        Check(module.RewardOpen == !failRebuild && module.OpenCount == 2,
            "a failed rebuild must close the old panel even if the old input lease was already held");
        module.SkipZombieModeRewardSelection(RunId);
        module.SkipZombieModeRewardSelection(RunId);
        module.SelectZombieModeReward(RunId, Card.Heal);
        Closed(state, module, Phase.Preparation);
        Check(module.AppliedRewards == 1 && string.Join(",", module.DeliveredNpcRewards) == "Preparation:Courier",
            "the pending NPC must arrive once after preparation, even on a failed rebuild");
    }

    private static void SaturatedBacklog()
    {
        var state = new ZombieModeRunState { RunId = RunId, CurrentWave = 10, PendingMilestoneRewardWave = 10,
            BonusSurgePicksPending = int.MaxValue };
        Only(state, Card.ProjectileBurn, Card.Heal);
        var module = new ZombieModeRuntimeModule(state);
        module.ShowZombieModeRewardSelection(RunId, true);
        Check(state.CurrentRewardNode.RemainingSelections == int.MaxValue, "bonus plus base and milestone must not wrap");
        state.OptionRuntime.ProjectileBurnStacks = 3;
        module.RefreshZombieModeRewardSelection(RunId, false);
        Check(state.CurrentRewardNode.RemainingSelections == 1 && module.OpenCount == 2,
            "even a saturated bonus backlog falls through to one regular pick in a single refresh");
        module.SkipZombieModeRewardSelection(RunId);
        Closed(state, module, Phase.ExtractionOpportunity);
    }

    private static void InsuranceCap()
    {
        var state = new ZombieModeRunState { RunId = RunId, CurrentWave = 4, PurificationPoints = 200, EarnedPurificationPoints = 200 };
        var module = new ZombieModeRuntimeModule(state);
        Only(state, Card.InsuranceRandom10, Card.InsuranceRandom20, Card.InsuranceNearFull,
            Card.InsuranceKeepOne, Card.ContractInsurance, Card.Heal);
        state.InsuranceState.RandomKeepRatio = 0.8f;
        module.ShowZombieModeRewardSelection(RunId, false);
        var node = state.CurrentRewardNode;
        Check(node.Options.Count == 1 && node.Options[0] == Card.Heal, "empty inventory cannot use a specified-item card at cap");
        var item = new ItemStatsSystem.Item();
        module.InsuranceCandidates.Add(item);
        module.RefreshZombieModeRewardSelection(RunId, false);
        Check(node.Options.Count == 3 && node.Options.Contains(Card.InsuranceKeepOne) && node.Options.Contains(Card.ContractInsurance)
            && node.Options.Contains(Card.Heal), "the first specified item is still valuable at 80%");
        module.InsuranceCandidates.Clear();
        module.SelectZombieModeReward(RunId, Card.ContractInsurance);
        Check(state.CurrentRewardNode == node && node.Options.Count == 1 && node.Options[0] == Card.Heal &&
            state.PurificationPoints == 200 && state.PollutionFromContracts == 0 && module.AppliedRewards == 0,
            "a stale purchase cannot charge or spend a pick after the last item disappears");
        module.InsuranceCandidates.Add(item);
        module.RefreshZombieModeRewardSelection(RunId, false);
        module.SelectZombieModeReward(RunId, Card.ContractInsurance);
        Check(state.CurrentRewardNode == null && state.InsuranceState.SpecifiedKeepItem == item &&
            state.PurificationPoints == 120 && state.PollutionFromContracts == 2, "one useful contract still works");
        state.CurrentWave = 6;
        module.ShowZombieModeRewardSelection(RunId, false);
        node = state.CurrentRewardNode;
        Check(node.Options.Count == 1 && node.Options[0] == Card.Heal, "all insurance is capped once the specified item is covered");
        node.Options.Add(Card.InsuranceNearFull);
        module.SelectZombieModeReward(RunId, Card.InsuranceNearFull);
        Check(state.CurrentRewardNode == node && state.PollutionFromContracts == 2 && module.AppliedRewards == 1 &&
            node.Options.Count == 1 && node.Options[0] == Card.Heal, "stale high-cost card cannot spend the next pick");
    }

    internal static void Run()
    {
        BossSequence();
        LastUpgrade();
        EmptyPools();
        BanAndRefresh();
        SkipAndRetry(false);
        SkipAndRetry(true);
        SaturatedBacklog();
        InsuranceCap();
        Console.WriteLine("Selection PASS: 59 boss picks, empty pools, bans, rerolls, skips, failed delivery/rebuild, saturation");
    }
}
