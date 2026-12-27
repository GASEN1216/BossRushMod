using System;
using System.Collections.Generic;
using BossRush;
using ItemStatsSystem;
using ItemStatsSystem.Data;
using Saves;

partial class Program
{
    private const string BannerFamily = "gz_grass_pup";
    private const int BannerItem = 500355;

    private static Item NewTestBanner()
    {
        return new Item { TypeID = BannerItem, Stackable = false };
    }

    private static void ResetBestiaryLedger()
    {
        BestiaryLedger.ResetStaticCaches();
        Reset();
        BestiaryLedger.EnsureSubscribed();
    }

    private static void StormPhaseSave()
    {
        ResetBestiaryLedger();
        LevelManager.Instance.IsBaseLevel = false;
        Check(BestiaryLedger.TryFlipWorldStage("Level_Zero"), "岚潮阶段接收入队");
        SavesSystem.Collect();
        Check(SavesSystem.Cache.ContainsKey(StormSurgeSaveData.StorageKey) && SavesSystem.Writes == 0,
            "官方只采集岚潮阶段到缓存");
        LevelManager.Instance.IsBaseLevel = true;
        BestiaryLedger.Tick();
        Check(SavesSystem.Writes == 1
            && BestiarySaveCodec.DecodeSurge((string)SavesSystem.Disk[StormSurgeSaveData.StorageKey]).WorldStage == 1,
            "只采集的岚潮阶段回基地后补写");
    }

    private static void BestiaryLedgerTransactions()
    {
        StormPhaseSave();
        ResetBestiaryLedger();
        bool stored;
        LevelManager.Instance.IsBaseLevel = false;
        Check(!BestiaryLedger.TryIssueBanner(BannerFamily, NewTestBanner(), out stored) && SavesSystem.Writes == 0,
            "旗帜事务不在出击中交付和存资产");
        LevelManager.Instance.IsBaseLevel = true;
        Item failed = NewTestBanner();
        SavesSystem.FailPhysical = 1;
        SavesSystem.StickSavingOnFailure = true;
        Check(!BestiaryLedger.TryIssueBanner(BannerFamily, failed, out stored) && !SavesSystem.IsSaving,
            "实物和标记进入缓存后，物理保存失败仍可恢复");
        Check(failed.IsBeingDestroyed && CharacterMainControl.Main.CharacterItem.Inventory.Count == 0
            && !BestiaryLedger.Data.BannersIssued.Contains(BannerFamily) && !SavesSystem.KeyExisits(BestiarySaveData.StorageKey)
            && !SavesSystem.KeyExisits("Item/MainCharacterItemData") && SavesSystem.Writes == 0,
            "物理保存失败精确撤回背包实物及对应缓存");

        ItemUtilities.DuringDelivery = () => { SavesSystem.Collect(); throw new InvalidOperationException("inventory notification"); };
        Check(BestiaryLedger.TryIssueBanner(BannerFamily, NewTestBanner(), out stored) && !stored,
            "官方入包后回调报错，按真实归属确认交付");
        Check(CharacterMainControl.Main.CharacterItem.Inventory.Count == 1
            && ((Dictionary<int, int>)SavesSystem.Disk["MainCharacterItemData_counts"])[BannerItem] == 1
            && SavesSystem.Disk.ContainsKey("Item/MainCharacterItemData") && SavedBannerIssued() && SavesSystem.Writes == 1,
            "重试保存同一笔背包实物和发放标记");
        Check(!BestiaryLedger.TryIssueBanner(BannerFamily, NewTestBanner(), out stored) && SavesSystem.Writes == 1
            && CharacterMainControl.Main.CharacterItem.Inventory.Count == 1, "持久标记拦住重复发旗");

        ResetBestiaryLedger();
        ItemUtilities.ThrowBeforePack = ItemUtilities.ThrowAfterBuffer = true;
        PlayerStorage.Inventory.Reject = true;
        CharacterMainControl.Main.CharacterItem.FailSaveOnce = true;
        Check(!BestiaryLedger.TryIssueBanner(BannerFamily, NewTestBanner(), out stored)
            && PlayerStorage.IncomingItemBuffer.Count == 0 && !BestiaryLedger.Data.BannersIssued.Contains(BannerFamily),
            "已入官方缓冲后资产采集失败，按收据撤回");
        SavesSystem.FailReadAfterSaveKey = BestiarySaveData.StorageKey;
        Check(!BestiaryLedger.TryIssueBanner(BannerFamily, NewTestBanner(), out stored)
            && PlayerStorage.IncomingItemBuffer.Count == 0 && !SavesSystem.KeyExisits("PlayerStorage_Buffer")
            && !SavesSystem.KeyExisits(BestiarySaveData.StorageKey),
            "缓冲快照写入后标记回读失败，清掉新资产和候选标记");
        Check(BestiaryLedger.TryIssueBanner(BannerFamily, NewTestBanner(), out stored) && stored
            && PlayerStorage.IncomingItemBuffer.Count == 1 && SavedBannerIssued()
            && ((List<ItemTreeData>)SavesSystem.Disk["PlayerStorage_Buffer"]).Count == 1,
            "仓库无位置时送官方缓冲，尽管通知抛错仍恰好同批保存一面");

        ResetBestiaryLedger();
        Item switched = NewTestBanner();
        ItemUtilities.DuringDelivery = () =>
        {
            SavesSystem.SetFile(2);
            SavesSystem.Save(BestiarySaveData.StorageKey, "{\"schemaVersion\":1,\"kills\":{\"new_slot_family\":3}}");
        };
        Check(!BestiaryLedger.TryIssueBanner(BannerFamily, switched, out stored) && switched.IsBeingDestroyed
            && BestiaryLedger.Kills("new_slot_family") == 3 && !SavedBannerIssued()
            && !BestiaryLedger.Data.BannersIssued.Contains(BannerFamily) && SavesSystem.Writes == 0,
            "官方投递通知同步换槽，撤回旧槽收据且不写新槽");

        ResetBestiaryLedger();
        LevelManager.Instance.IsBaseLevel = false;
        const string bossId = "dragon_descendant";
        GameClock.Day = 12;
        SavesSystem.Save(BestiarySaveData.StorageKey, "{\"schemaVersion\":99}");
        BestiarySaveData source = BestiaryLedger.Data;
        for (int attempt = 0; attempt < 2; attempt++)
            Check(!BestiaryLedger.CanAwardMapBossReward(bossId, BestiaryLedger.CurrentDay(), source)
                && !BestiaryLedger.RecordMapBossReward(bossId, BestiaryLedger.CurrentDay(), source) && SavesSystem.Writes == 0,
                "受保护档两次打倒的专属发放都被拦截");
        SavesSystem.SetFile(1);
        Check(!BestiaryLedger.RecordMapBossReward(bossId, 12, source), "专属物投递中换槽后旧槽快照不能记到新槽");
        source = BestiaryLedger.Data;
        Check(BestiaryLedger.CanAwardMapBossReward(bossId, 12, source) && BestiaryLedger.RecordMapBossReward(bossId, 12, source),
            "健康新槽当日第一次专属掉落可记");
        source = BestiaryLedger.Data;
        Check(!BestiaryLedger.CanAwardMapBossReward(bossId, 12, source) && !BestiaryLedger.RecordMapBossReward(bossId, 12, source)
            && BestiaryLedger.CanAwardMapBossReward(bossId, 13, source) && !BestiaryLedger.CanAwardMapBossReward(bossId, -1, source),
            "健康新槽同日只发一次，次日可发，时钟缺失拒发");

        Check(BestiaryLedger.RecordSeenDrops("first_family", new List<int> { 12, 12, 34 })
            && !BestiaryLedger.RecordSeenDrops("first_family", new List<int> { 12, 34 })
            && BestiaryLedger.RecordSeenDrops("second_family", new List<int> { 12 }),
            "同一家族重复物去重，相同 TypeID 按不同家族单独记录");
        BestiaryKillAccounting();
        LevelManager.Instance.IsBaseLevel = true;
        BestiaryLedger.Tick();
        SavesSystem.Cache.Clear();
        foreach (var entry in SavesSystem.Disk) SavesSystem.Cache.Add(entry.Key, entry.Value);
        BestiaryLedger.ResetStaticCaches();
        Check(BestiaryLedger.Data.SeenDrops["first_family"].Count == 2
            && BestiaryLedger.Data.SeenDrops["second_family"].Contains(12), "掉落入账经正式编码并从保存缓存读回");
        BestiaryLedger.ResetStaticCaches();
    }

    /// <summary>
    /// 从死亡记账入口 CollectKill 走三种结果（2026-12-09 复审 028）：伙伴补刀、主角打中过后被环境收尾、全程没参与；
    /// 另带主角直接打倒与同一只重复派发。
    /// </summary>
    private static void BestiaryKillAccounting()
    {
        const string family = "kill_accounting_family";
        var companion = new CharacterMainControl { Team = Teams.player };
        PetNestCompanionAgent.Companions.Add(companion.Health);
        var bystander = new CharacterMainControl { Team = 1 };
        Func<bool, CharacterMainControl> victim = touched =>
        {
            var character = new CharacterMainControl { Team = 1, Component = new BestiaryMember { FamilyId = family, PlayerTouched = touched } };
            character.Health.Owner = character;
            return character;
        };
        try
        {
            int before = BestiaryLedger.Kills(family);
            var finishedByCompanion = victim(false);
            BestiaryLedger.CollectKill(finishedByCompanion.Health, new DamageInfo { fromCharacter = companion });
            Check(BestiaryLedger.Kills(family) == before + 1, "伙伴补刀经死亡记账入口记一只");
            BestiaryLedger.CollectKill(finishedByCompanion.Health, new DamageInfo { fromCharacter = companion });
            Check(BestiaryLedger.Kills(family) == before + 1, "同一只的重复死亡派发不重记");
            BestiaryLedger.CollectKill(victim(true).Health, new DamageInfo());
            Check(BestiaryLedger.Kills(family) == before + 2, "主角打中过、最后被环境收尾也记一只");
            BestiaryLedger.CollectKill(victim(true).Health, new DamageInfo { fromCharacter = bystander });
            Check(BestiaryLedger.Kills(family) == before + 3, "主角打中过、最后被别的怪补刀也记一只");
            BestiaryLedger.CollectKill(victim(false).Health, new DamageInfo());
            BestiaryLedger.CollectKill(victim(false).Health, new DamageInfo { fromCharacter = bystander });
            Check(BestiaryLedger.Kills(family) == before + 3, "主角方全程没参与的不记");
            BestiaryLedger.CollectKill(victim(false).Health, new DamageInfo { fromCharacter = CharacterMainControl.Main });
            Check(BestiaryLedger.Kills(family) == before + 4, "主角直接打倒记一只");

            // 联机房主分账（CoopBestiaryKills 在这里是替身，只看 CollectKill 有没有照它说的做）
            int settled = CoopBestiaryKills.Settled;
            CoopBestiaryKills.Teammate = bystander;
            CoopBestiaryKills.Local = false;
            BestiaryLedger.CollectKill(victim(false).Health, new DamageInfo { fromCharacter = bystander });
            Check(CoopBestiaryKills.Settled == settled + 1 && BestiaryLedger.Kills(family) == before + 4, "队友一击打倒：过得了过滤、交给分账，本机不记");
            BestiaryLedger.CollectKill(victim(true).Health, new DamageInfo { fromCharacter = bystander });
            Check(CoopBestiaryKills.Settled == settled + 2 && BestiaryLedger.Kills(family) == before + 4, "只有队友参与的不进本机的账");
            CoopBestiaryKills.Local = true;
            BestiaryLedger.CollectKill(victim(true).Health, new DamageInfo { fromCharacter = bystander });
            Check(CoopBestiaryKills.Settled == settled + 3 && BestiaryLedger.Kills(family) == before + 5, "本机也有份的照记一只");
            CoopBestiaryKills.Teammate = null;
            BestiaryLedger.CollectKill(victim(false).Health, new DamageInfo { fromCharacter = bystander });
            Check(CoopBestiaryKills.Settled == settled + 3 && BestiaryLedger.Kills(family) == before + 5, "不是队友打的、也没人打中过的，到不了分账");

            // 队友收到房主分来的击杀（first: false）：加数、图鉴只响一声，自己那次「第一次打倒」留着
            const string shared = "shared_kill_family";
            int plays = BestiaryHitFeel.Plays;
            Check(BestiaryLedger.RecordKill(shared, false, BestiarySlot.Common, false) && BestiaryLedger.RecordKill(shared, false, BestiarySlot.Common, false)
                && BestiaryLedger.Kills(shared) == 2 && !BestiaryLedger.KilledFirst(shared, false) && BestiaryHitFeel.Plays == plays + 1,
                "分来的本体两只：数加二，不占第一次打倒，只在点亮时响一声");
            Check(BestiaryLedger.RecordKill(shared, true, BestiarySlot.Common, false) && BestiaryLedger.RecordKill(shared, true, BestiarySlot.Common, false)
                && BestiaryLedger.StormKills(shared) == 2 && !BestiaryLedger.KilledFirst(shared, true) && BestiaryHitFeel.Plays == plays + 2,
                "分来的岚染另算一种，也只响一声");
            Check(BestiaryLedger.RecordKill(shared, false, BestiarySlot.Common) && BestiaryLedger.Kills(shared) == 5 && BestiaryLedger.KilledFirst(shared, false),
                "自己打倒的照旧记第一次打倒");
        }
        finally
        {
            PetNestCompanionAgent.Companions.Clear();
            CoopBestiaryKills.Teammate = null;
            CoopBestiaryKills.Local = true;
        }
    }

    private static bool SavedBannerIssued()
    {
        object raw;
        return SavesSystem.Disk.TryGetValue(BestiarySaveData.StorageKey, out raw)
            && BestiarySaveCodec.Decode((string)raw).BannersIssued.Contains(BannerFamily);
    }
}

struct DamageInfo { public CharacterMainControl fromCharacter; }
static class Team { public static bool IsEnemy(int first, int second) { return first != second; } }
static class Teams { public const int player = 0; }

namespace BossRush
{
    internal enum BestiarySlot { Common, Lair, Rare }
    internal sealed class BestiaryFamily { internal BestiarySlot Slot; }
    internal sealed class BestiaryCatalogData { internal BestiaryFamily Family(string id) { return null; } }
    internal static class BestiaryData
    {
        internal const string LogPrefix = "[Bestiary] ";
        internal static BestiaryCatalogData Catalog { get { return null; } }
    }
    internal sealed class BestiaryMember { internal string FamilyId; internal bool Storm; internal bool PlayerTouched; }
    internal static class BestiaryEcology { internal static bool IsBrood(BestiaryMember member) { return false; } }
    internal static class BestiaryMapChampion { internal static string KillIdOf(CharacterMainControl character) { return null; } }
    /// <summary>联机分账的替身：Teammate 是「队友」，Local 是分账后本机记不记，Settled 数到了分账几次。</summary>
    internal static class CoopBestiaryKills
    {
        internal static CharacterMainControl Teammate;
        internal static bool Local = true;
        internal static int Settled;
        internal static bool ByTeammate(CharacterMainControl killer) { return killer != null && ReferenceEquals(killer, Teammate); }
        internal static bool Settle(BestiaryMember member, CharacterMainControl killer, string id, bool storm) { Settled++; return Local; }
    }
    internal static class PetNestCompanionAgent
    {
        internal static readonly HashSet<Health> Companions = new HashSet<Health>();
        internal static bool IsCompanionHealth(Health health) { return health != null && Companions.Contains(health); }
    }
    internal static class BestiaryHitFeel { internal static int Plays; internal static void PlayUi() { Plays++; } }
    internal static class F3GameplayValidationRunner
    {
        internal static bool AutotestWriteAllowed(out string error) { error = "fixture does not exercise Dev writes"; return false; }
    }
}
