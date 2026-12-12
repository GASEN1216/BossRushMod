using System;
using BossRush;
using ItemStatsSystem;
using Saves;

namespace BossRush
{
    // 固定活动日期，奖品的实例化、合堆与发放进度都由生产方法处理。
    internal partial class BirthdayGrant
    {
        private const int birthdayCakeTypeId = 500002;
        internal int Banners;
        private void ShowBirthdayBanner() { Banners++; }
        internal void Claim() { CheckAndGiveDecemberBirthdayCake(); }

        static class BirthdayCalendar
        {
            public const int CurrentYear = 2026;
            public static bool GiftSeasonNow { get { return true; } }
            public static string GiftKey(int year) { return "gift" + year; }
            public static string GiftProgressKey(int year) { return "sent" + year; }
            public static string ParcelLine(int year) { return null; }
            public static bool TryGetYearGift(int year, out int research, out int count, out int keepsake)
            {
                research = 500450;
                count = 3;
                keepsake = 500451;
                return true;
            }
        }

        static class EquipmentHelper { public static void AddTagToItem(Item item, string tag) { } }
        static class Mathf { public static int Clamp(int n, int min, int max) { return Math.Clamp(n, min, max); } }
    }
}

partial class Program
{
    static void BirthdayGrantTransactions()
    {
        Reset();
        var grant = new BirthdayGrant();
        var pack = CharacterMainControl.Main.CharacterItem.Inventory;
        int first = ItemAssetsCollection.Instances.Count;
        ItemAssetsCollection.MissingPrefabId = 500451;
        grant.Claim();
        Check(!SavesSystem.KeyExisits("sent2026") && !SavesSystem.KeyExisits("gift2026") && pack.Count == 0
            && ItemAssetsCollection.Instances[first].Destroyed && ItemAssetsCollection.Instances[first + 1].Destroyed,
            "missing final gift prefab discards earlier items without issuing a fallback shell");

        ItemAssetsCollection.MissingPrefabId = 0;
        pack.Capacity = 2;
        PlayerStorage.Inventory.Capacity = 1;
        var carried = new Item { TypeID = 500450, StackCount = 19 };
        var stored = new Item { TypeID = 500450, StackCount = 19 };
        pack.AddItem(carried);
        PlayerStorage.Inventory.AddItem(stored);
        ItemUtilities.ThrowBeforeBuffer = true;
        grant.Claim();
        Check(OfficialQuestItems.HeldInBackpack(500002) == 1 && carried.StackCount == 19 && stored.StackCount == 19
            && PlayerStorage.IncomingItemBuffer.Count == 0 && SavesSystem.Load<int>("sent2026") == 1
            && !SavesSystem.KeyExisits("gift2026") && grant.Banners == 0,
            "failed parcel rolls back both partial merges and keeps only the delivered cake");

        ItemUtilities.ThrowBeforeBuffer = false;
        ItemUtilities.ThrowAfterBuffer = true;
        grant.Claim();
        grant.Claim();
        var inbox = PlayerStorage.IncomingItemBuffer;
        Check(OfficialQuestItems.HeldInBackpack(500002) == 1 && carried.StackCount == 20 && stored.StackCount == 20
            && inbox.Count == 2 && inbox[0].RootTypeID == 500450 && inbox[0].Count == 1 && inbox[1].RootTypeID == 500451
            && SavesSystem.Load<bool>("gift2026") && grant.Banners == 1,
            "retry delivers only the shortfall and respects receipts despite failed courier notifications");
    }
}
