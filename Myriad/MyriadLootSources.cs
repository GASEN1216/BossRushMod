namespace BossRush
{
    /// <summary>按实际正反面的房型筛选。共用收藏品仍可按全图规则落下。</summary>
    internal static class MyriadLootSources
    {
        internal static bool IsCraftingMaterial(int typeId)
        {
            return typeId == BossRushItemIds.MyriadDoorStud || typeId == BossRushItemIds.MyriadBurrPuzzle ||
                   typeId == BossRushItemIds.MyriadTiffin;
        }

        internal static bool Eligible(string kit, bool center, int typeId)
        {
            var entry = CollectibleCatalog.Get(typeId);
            if (entry == null || entry.Value > 100000 || entry.Value < 0) return false;
            if (entry.Series != CollectibleSeries.Myriad) return true;
            switch (typeId)
            {
                case BossRushItemIds.MyriadDoorStud:
                case BossRushItemIds.MyriadBlankPlaque: return kit.StartsWith("hall", System.StringComparison.Ordinal);
                case BossRushItemIds.MyriadTassel:
                case BossRushItemIds.MyriadLanternCore: return kit.StartsWith("roof", System.StringComparison.Ordinal);
                case BossRushItemIds.MyriadWindowPaper: return kit == "hall22";
                case BossRushItemIds.MyriadBurrPuzzle: return kit == "hall21";
                case BossRushItemIds.MyriadBambooCopter: return kit == "hall23";
                case BossRushItemIds.MyriadInkstick: return kit == "hall12";
                case BossRushItemIds.MyriadTeaToad: return kit == "hall19";
                case BossRushItemIds.MyriadEightRings: return kit == "hall16";
                case BossRushItemIds.MyriadShadowGeneral: return kit == "hall10";
                case BossRushItemIds.MyriadTiffin: return kit == "hall02";
                case BossRushItemIds.MyriadKaleidoscope: return kit == "hall13";
                case BossRushItemIds.MyriadAlmanac: return kit == "hall14";
                case BossRushItemIds.MyriadExtraDrawer: return kit == "hall26";
                case BossRushItemIds.MyriadHouseBottle: return kit.StartsWith("well", System.StringComparison.Ordinal);
                case BossRushItemIds.MyriadGiltCage: return kit == "hall15";
                case BossRushItemIds.MyriadHouseScroll: return center;
                default: return false;
            }
        }
    }
}
