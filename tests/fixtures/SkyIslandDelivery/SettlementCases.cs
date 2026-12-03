using System;
using ItemStatsSystem;

namespace ItemStatsSystem
{
    public sealed partial class Item
    {
        public string DisplayName { get { return TypeID.ToString(); } }
    }
}

namespace BossRush
{
    internal sealed partial class SettlementCases
    {
        private const string _npcId = "test", LogPrefix = "", RewardKeyPrefix = "gift_";
        private const int BandageTypeId = 10;
        private uint? bandageRaid;
        private bool grantingReward;

        internal sealed class PermanentDuckNpcStoryEvent { internal int level = 8, rewardTypeId = 20, rewardCount = 2; }
        internal sealed class PermanentDuckNpcData { internal PermanentDuckNpcStoryEvent[] StoryEvents; }
        private static class LastShiftRaidScene { internal const string LogTag = ""; }
        private static class Debug { internal static void LogWarning(string message) { } }
        private static class RaidUtilities { internal static class CurrentRaid { internal const uint ID = 7; } }
        private static string SeenKey(int level) { return "story_seen_" + level; }
        private static class L10n { internal static string T(string zh, string en) { return en; } }
        private static class NotificationText { internal static void Push(string value) { } }
        private static class Mathf
        {
            internal static int Clamp(int value, int min, int max) { return Math.Min(max, Math.Max(value, min)); }
        }
        private static class AffinityManager
        {
            internal static bool Seen, Claimed;
            internal static bool HasTriggeredStory(string id, int level) { return Seen; }
            internal static void MarkStoryTriggered(string id, int level) { }
            internal static bool HasTriggeredEvent(string id, string key) { return Seen; }
            internal static void MarkEventTriggered(string id, string key) { Seen = true; }
            internal static bool HasClaimedReward(string id, string key) { return Claimed; }
            internal static void MarkRewardClaimed(string id, string key) { Claimed = true; }
        }

        internal static void Run(Action<bool, string> check)
        {
            var pack = new Inventory { Capacity = 1 };
            CharacterMainControl.Main = new CharacterMainControl { CharacterItem = new Item { Inventory = pack } };
            var cases = new SettlementCases();
            var story = new PermanentDuckNpcStoryEvent();
            var data = new PermanentDuckNpcData { StoryEvents = new[] { story } };
            ItemAssetsCollection.MissingPrefab = true;
            cases.CompleteStory(story, "NPC");
            check(AffinityManager.Seen && !AffinityManager.Claimed, "missing prefab preserves earned gift");
            ItemAssetsCollection.MissingPrefab = false;
            pack.AfterAdd = item => cases.RetrySeenRewards(data, "NPC");
            ItemUtilities.ThrowAfterOwnership = true;
            cases.RetrySeenRewards(data, "NPC");
            cases.RetrySeenRewards(data, "NPC");
            pack.AfterAdd = null;
            check(AffinityManager.Claimed && pack.Content.Count == 1 && pack.Content[0].StackCount == 2
                && PlayerStorage.IncomingItemBuffer.Count == 0,
                "next talk restores both gifts once, including a post-transfer exception");
            ItemUtilities.ThrowAfterOwnership = false;
            check(GiveStub(CharacterMainControl.Main) && ItemAssetsCollection.Last.AgentUtilities.ActiveAgent != null,
                "full pack puts the ticket on the ground with a delivery receipt");
            check(cases.GiveBandage(CharacterMainControl.Main) && ItemAssetsCollection.Last.AgentUtilities.ActiveAgent != null,
                "full pack puts the bandage on the ground");
            Item first = ItemAssetsCollection.Last;
            check(!cases.GiveBandage(CharacterMainControl.Main) && ReferenceEquals(first, ItemAssetsCollection.Last),
                "later interaction in the same raid does not create another bandage");
        }
    }
}
