using System;
using System.Collections.Generic;

namespace SubjectEvidence
{
    internal sealed class F3AutotestStepRecord { internal string Id; }
    internal sealed class F3AutotestAssertion { internal bool Passed; }
    internal sealed class BestiaryMechanicState { internal int DevLeapSequence; internal int Loot = -1; }
    internal enum BestiaryLostState { Held, Ground }
    internal sealed partial class BestiaryLostItems
    {
        internal sealed class Entry { internal BestiaryLostState State; internal Character Thief; internal bool FromGround; }
        internal readonly Entry[] entries = { new Entry() };
    }
    internal sealed class BestiaryRaid { internal readonly BestiaryLostItems LostItems = new BestiaryLostItems(); }
    internal sealed class BestiaryMember
    {
        internal string FamilyId = "wh_mimic";
        internal bool Alive = true, Destroyed;
        internal readonly Character Character = new Character();
        internal readonly BestiaryMechanicState State = new BestiaryMechanicState();
        internal BestiaryMechanicState Mech { get { return State; } }
        internal BestiaryLeapFxReceipt DevLeapFx;
        internal int GetInstanceID() { return GetHashCode(); }
        public static bool operator ==(BestiaryMember a, BestiaryMember b)
        {
            bool noA = ReferenceEquals(a, null) || a.Destroyed, noB = ReferenceEquals(b, null) || b.Destroyed;
            return noA || noB ? noA && noB : ReferenceEquals(a, b);
        }
        public static bool operator !=(BestiaryMember a, BestiaryMember b) { return !(a == b); }
        public override bool Equals(object obj) { return ReferenceEquals(this, obj); }
        public override int GetHashCode() { return base.GetHashCode(); }
    }

    // 渲染替身仅能在发射某个图层时返回 null。两相的图层组合、成员归属、起落编号和最终断言全部来自 Dev 代码。
    internal class Character
    {
        internal readonly Transform transform = new Transform();
        internal sealed class Transform { internal Vector3 position = new Vector3(); }
    }
    internal struct Vector3
    {
        internal static Vector3 up { get { return new Vector3(); } }
        public static Vector3 operator +(Vector3 a, Vector3 b) { return a; }
        public static Vector3 operator *(Vector3 a, float b) { return a; }
    }
    internal enum BestiaryFxB1 { GaitLeap }
    internal enum BestiaryFxTex { DustCloud, BrushRing, InkSplatter }
    internal static class Mathf { internal static float Max(float a, float b) { return Math.Max(a, b); } }
    internal static class Color { internal static int Lerp(int a, int b, float f) { return 0; } }
    internal static class BossRushInkSkin { internal const int SfxBrushSweep = 1, SfxWarDrum = 2; }
    internal static class ArenaTrialsFx
    {
        internal const float GroundLift = 0.1f;
        internal static void SoundAt(int sound, Vector3 at) { }
    }
    internal static class BestiaryMechanicJudge { internal static class LeapSlam { internal const float Radius = 1.8f; } }
    internal static class BestiaryFxShared
    {
        internal const int WarmGrey = 0, PaperRice = 1, Ink = 2;
        internal static int Notes;
        internal static void Note(BestiaryFxB1 id) { Notes++; }
        internal static string Puffs(params object[] values) { return "dust"; }
        internal static string Ring(params object[] values) { return "ring"; }
        internal static string Chips(params object[] values) { return "chips"; }
        internal static string Decal(params object[] values) { return "decal"; }
    }
    internal static partial class BestiaryAbilityFx
    {
        internal static string Missing;
        private static object TryPlayBurst(Vector3 at, string layer) { return layer == Missing ? null : new object(); }
        private static void Warn(string text, Exception e) { throw new InvalidOperationException(text, e); }
    }

    internal partial class Runner
    {
        private static readonly BestiaryRaid raid = new BestiaryRaid();
        private static BestiaryRaid BestiaryP7Raid() { return raid; }
        private F3AutotestStepRecord _shownRecord, _activeBestiaryStep, _bestiaryFxB1LeapStep;
        private BestiaryMember _shownMember, _bestiaryFxB1Leaper;
        private int _bestiaryFxB1ExpectedLeap;
        private void BestiaryFxB1Own() { }
        private F3AutotestAssertion AutotestAssertion(string label, string outcome, string why, string metrics)
        { return new F3AutotestAssertion { Passed = outcome == "PASS" }; }
        private F3AutotestAssertion AutotestBool(string label, bool ok, string why, string metrics)
        { return new F3AutotestAssertion { Passed = ok }; }

        internal static void Verify(Action<bool, string> check)
        {
            var bystander = new BestiaryMember { FamilyId = "fm_grain_thief" };
            var carrier = new BestiaryMember { FamilyId = "fm_grain_thief" };
            var entry = raid.LostItems.entries[0];
            entry.State = BestiaryLostState.Held;
            entry.Thief = carrier.Character;
            bystander.Mech.Loot = carrier.Mech.Loot = 0;
            var thieves = new List<BestiaryMember> { bystander, carrier };
            thieves.RemoveAll(m => !BestiaryHoldsStolenItem(m));
            check(thieves.Count == 1 && ReferenceEquals(thieves[0], carrier), "only the registered carrier survives selection even when the closer thief references the same slot");
            entry.FromGround = true;
            check(!BestiaryHoldsStolenItem(carrier), "a reused slot carrying scavenged materials is not the stolen bait");
            entry.FromGround = false;
            entry.State = BestiaryLostState.Ground;
            check(!BestiaryHoldsStolenItem(carrier), "a previously dropped item cannot designate a carrier");

            var runner = new Runner();
            var step = new F3AutotestStepRecord { Id = "BEST_AUTO_P11_MIMIC_WH" };
            var first = new BestiaryMember();
            var second = new BestiaryMember();
            var both = new List<BestiaryMember> { first, second };
            var picked = first;
            check(runner.BestiaryP11SelectMimic(step, "wh_mimic", both, ref picked), "first mimic bound for this step");
            picked = second;
            check(runner.BestiaryP11SelectMimic(step, "wh_mimic", both, ref picked) && ReferenceEquals(picked, first),
                "another family member becoming nearest cannot replace this step's mimic");
            both.Remove(first);
            picked = second;
            check(!runner.BestiaryP11SelectMimic(step, "wh_mimic", both, ref picked), "living mimic that left the raid cannot be replaced");
            first.Destroyed = true;
            picked = second;
            check(!runner.BestiaryP11SelectMimic(step, "wh_mimic", both, ref picked) && ReferenceEquals(picked, null),
                "Unity-destroyed bound mimic cannot be replaced by another live member of its family");
            first = new BestiaryMember();
            runner._activeBestiaryStep = step = new F3AutotestStepRecord { Id = "BEST_AUTO_FXB1_REAL_LEAP" };
            runner.BestiaryFxB1WatchLeap(step, first);
            PlayMemberLeapFx(first, first.State, false);
            check(!runner.BestiaryFxB1AssertLeap("leap").Passed, "takeoff alone cannot certify a landing");
            PlayMemberLeapFx(second, second.State, false);
            PlayMemberLeapFx(second, second.State, true);
            check(!runner.BestiaryFxB1AssertLeap("leap").Passed, "first leaper cannot borrow a second actor's complete leap");
            BestiaryAbilityFx.Missing = "decal";
            PlayMemberLeapFx(first, first.State, true);
            check(BestiaryFxShared.Notes >= 4 && !runner.BestiaryFxB1AssertLeap("leap").Passed,
                "global FX calls and a partial landing cannot certify all landing layers");
            BestiaryAbilityFx.Missing = null;
            PlayMemberLeapFx(first, first.State, false);
            PlayMemberLeapFx(first, first.State, true);
            check(!runner.BestiaryFxB1AssertLeap("leap").Passed, "a later jump from the same actor cannot fill the missing landing");
            runner.BestiaryFxB1WatchLeap(step, first);
            PlayMemberLeapFx(first, first.State, false);
            PlayMemberLeapFx(first, first.State, true);
            check(runner.BestiaryFxB1AssertLeap("leap").Passed, "the tracked actor's full takeoff and landing certify this single jump");
        }
    }
}
