using System;
using ItemStatsSystem;
using ItemStatsSystem.Stats;

namespace BossRush
{
    internal sealed partial class ArenaTrials
    {
        private const string LogPrefix = "arena trial fixture";
        private ArenaTrialPart[] parts;
        internal static ArenaTrials Active { get; set; }
        internal bool IsRaidMode { get; set; }
        internal static void End() { Active = null; }

        internal static void TestLateStatAttachment(Action<bool, string> check)
        {
            var trial = new ArenaTrials();
            var contribution = new ArenaTrialPart();
            trial.parts = new[] { contribution };
            var player = new CharacterMainControl("equipped-late-stat");
            CharacterMainControl.Main = player;
            var distance = new Stat();
            distance.AfterAdd = () => { throw new InvalidOperationException("stat dirty subscriber"); };
            player.CharacterItem.Stats["ViewDistance"] = distance;
            trial.ApplyPlayerStats();
            check(distance.Modifiers.Count == 1 && trial.playerRecords.Count == 1,
                "failed notification leaves exactly one owned modifier with a cleanup record");
            Modifier initial = distance.Modifiers[0];

            var viewAngle = new Stat();
            player.CharacterItem.Stats["ViewAngle"] = viewAngle;
            trial.ApplyPlayerStats();
            check(distance.Modifiers.Count == 1 && ReferenceEquals(distance.Modifiers[0], initial)
                && viewAngle.Modifiers.Count == 1 && viewAngle.Modifiers[0].Value == -0.5f,
                "identical snapshot fills the newly created stat and leaves existing ones attached");

            contribution.ViewDistance = 0.75f;
            trial.ApplyPlayerStats();
            check(distance.Modifiers.Count == 1 && !ReferenceEquals(distance.Modifiers[0], initial)
                && distance.Modifiers[0].Value == -0.25f,
                "changed snapshot removes the old tracked modifier before adding the new one");
        }
    }

    internal sealed class ArenaTrialPart
    {
        internal float ViewDistance = 0.5f;
        internal void ContributePlayer(ref ArenaTrialPlayerStats stats)
        {
            stats.ViewAngle = 0.5f;
            stats.ViewDistance = ViewDistance;
        }
        internal void ContributeFoe(CharacterMainControl foe, ref ArenaTrialFoeStats stats) { }
    }

    internal static class ArenaTrialsTuning { internal const float VisionFloor = 0.1f; }
    internal static class ZombieModeStatNames
    {
        internal const string WalkSpeed = "WalkSpeed", RunSpeed = "RunSpeed", StaminaRecoverRate = "StaminaRecoverRate";
        internal const string MaxHealth = "MaxHealth", ReloadSpeedGain = "ReloadSpeedGain";
        internal const string GunDamageMultiplier = "GunDamageMultiplier", MeleeDamageMultiplier = "MeleeDamageMultiplier";
    }
}
