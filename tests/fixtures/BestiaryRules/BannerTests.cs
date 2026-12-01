using System;
using System.Collections.Generic;
using BossRush;

// P4 旗帜：门槛档位、合计击杀点亮、只发一次、加成倍率、页签那一行、礼物分配。
// 直接编生产文件 Bestiary/Banner/BestiaryBannerRules.cs 与 Integration/Bestiary/BestiaryItemIds.cs（都只用 System），
// 合计击杀经生产 BestiaryLedgerRules.RecordKill 记出来再判；每条拒收配一条刚好通过的边界（反向样本）。
internal static partial class Program
{
    private static void BannerTests()
    {
        BannerThresholdConstants();
        BannerTierBySlotAndId();
        BannerEveryBannerHasATier();
        BannerLitBoundaries();
        BannerCombinedKillsLight();
        BannerBonusScales();
        BannerProgressText();
        BannerGiftTable();
    }

    private static void BannerThresholdConstants()
    {
        Check(BestiaryBannerRules.CommonThreshold == 50 && BestiaryBannerRules.EliteThreshold == 25
              && BestiaryBannerRules.RareThreshold == 10 && BestiaryBannerRules.LairThreshold == 5, "banner thresholds are 50 / 25 / 10 / 5");
        Check(BestiaryBannerRules.Threshold(BestiaryBannerTier.Common) == 50 && BestiaryBannerRules.Threshold(BestiaryBannerTier.Elite) == 25
              && BestiaryBannerRules.Threshold(BestiaryBannerTier.Rare) == 10 && BestiaryBannerRules.Threshold(BestiaryBannerTier.Lair) == 5,
            "tier maps to its threshold");
        Check(BestiaryBannerRules.Threshold(BestiaryBannerTier.None) == 0, "no banner means threshold 0");
        Check(BestiaryBannerRules.GiftAffinity == 100, "a favourite banner is worth 100 affinity (quality 4 in the LikedBy table)");
        Check(BestiaryBannerRules.DingdangNpcId == "goblin_dingdang" && BestiaryBannerRules.YuZhiNpcId == "nurse_yuzhi", "giftee npc ids");
    }

    private static void BannerTierBySlotAndId()
    {
        Check(BestiaryBannerRules.TierOf("gz_scav_duckling", true, BestiarySlot.Common) == BestiaryBannerTier.Common, "common slot -> common");
        Check(BestiaryBannerRules.TierOf("gz_lantern_duck", true, BestiarySlot.Night) == BestiaryBannerTier.Common, "night slot -> common");
        Check(BestiaryBannerRules.TierOf("gz_puddle_duck", true, BestiarySlot.Weather) == BestiaryBannerTier.Common, "weather slot -> common");
        Check(BestiaryBannerRules.TierOf("gz_golden_duck", true, BestiarySlot.Rare) == BestiaryBannerTier.Rare, "rare slot -> rare");
        Check(BestiaryBannerRules.TierOf("gz_duckling_foreman", true, BestiarySlot.Elite) == BestiaryBannerTier.Elite, "elite slot -> elite");
        Check(BestiaryBannerRules.TierOf("gz_lair_rustslime", true, BestiarySlot.Lair) == BestiaryBannerTier.Lair, "lair slot -> lair");
        // 还没进家族表的特殊家族照 id 认档（名册 2.5：拟态和斥候按稀有，赤月夜家族和风痕按精英）。
        Check(BestiaryBannerRules.TierOf("gz_mimic", false, BestiarySlot.Common) == BestiaryBannerTier.Rare, "mimic -> rare even off-table");
        Check(BestiaryBannerRules.TierOf("all_scout_drone", false, BestiarySlot.Common) == BestiaryBannerTier.Rare, "scout drone -> rare");
        Check(BestiaryBannerRules.TierOf("gz_redmoon_bloodmud", false, BestiarySlot.Common) == BestiaryBannerTier.Elite, "red moon family -> elite");
        Check(BestiaryBannerRules.TierOf("all_windscar", false, BestiarySlot.Common) == BestiaryBannerTier.Elite, "windscar -> elite");
        Check(BestiaryBannerRules.TierOf("tg_lair_mudeel", false, BestiarySlot.Common) == BestiaryBannerTier.Lair, "lair id -> lair even off-table");
        // 数据表以后补上这些家族时写成什么槽位，档位都不变（id 优先）。
        Check(BestiaryBannerRules.TierOf("gz_mimic", true, BestiarySlot.Common) == BestiaryBannerTier.Rare
              && BestiaryBannerRules.TierOf("all_windscar", true, BestiarySlot.Rare) == BestiaryBannerTier.Elite, "special ids win over the slot");
        // 反向：小动物、岚化 id、空 id、表外的普通 id 都没有旗。
        Check(BestiaryBannerRules.TierOf("gz_critter_sparrow", true, BestiarySlot.Common) == BestiaryBannerTier.None, "critters get no banner");
        Check(BestiaryBannerRules.TierOf("gz_lair_rustslime_storm", true, BestiarySlot.Lair) == BestiaryBannerTier.None, "storm id is not a banner family");
        Check(BestiaryBannerRules.TierOf(null, true, BestiarySlot.Common) == BestiaryBannerTier.None
              && BestiaryBannerRules.TierOf("", true, BestiarySlot.Common) == BestiaryBannerTier.None, "empty id");
        Check(BestiaryBannerRules.TierOf("gz_unknown_thing", false, BestiarySlot.Common) == BestiaryBannerTier.None, "off-table ordinary id has no tier");
        Check(BestiaryBannerRules.TierOf("gz_unknown_thing", true, (BestiarySlot)99) == BestiaryBannerTier.None, "unknown slot has no tier");
    }

    /// <summary>BestiaryItemIds 里 89 面旗逐面有档位，表里有的家族槽位推出的档与 id 规则一致；档位件数照名册。</summary>
    private static void BannerEveryBannerHasATier()
    {
        BestiaryCatalogData catalog = BestiaryCatalog.BuiltIn();
        var counts = new Dictionary<BestiaryBannerTier, int>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < BestiaryItemIds.BannerCount; i++)
        {
            int typeId = BestiaryItemIds.BannerFirst + i;
            string key = BestiaryItemIds.Key(typeId);
            Check(key != null && key.StartsWith("Banner_", StringComparison.Ordinal), "banner key " + typeId);
            string id = key.Substring("Banner_".Length);
            Check(seen.Add(id), "banner family listed once: " + id);
            Check(BestiaryItemIds.Banner(id) == typeId && BestiaryItemIds.Banner(id + "_storm") == typeId, "storm shares the banner: " + id);
            BestiaryFamily family = catalog.Family(id);
            BestiaryBannerTier tier = BestiaryBannerRules.TierOf(id, family != null, family != null ? family.Slot : BestiarySlot.Common);
            Check(tier != BestiaryBannerTier.None, "every banner family has a tier: " + id);
            int n;
            counts.TryGetValue(tier, out n);
            counts[tier] = n + 1;
        }
        // 60 个家族：8 张群系各 5 个普通 / 夜行 / 天气、天空岛 3 个 = 43；稀有 9 + 拟态 9 + 斥候 = 19；精英 8 + 赤月夜 9 + 风痕 = 18；巢穴主 9。
        Check(counts[BestiaryBannerTier.Common] == 43 && counts[BestiaryBannerTier.Rare] == 19
              && counts[BestiaryBannerTier.Elite] == 18 && counts[BestiaryBannerTier.Lair] == 9,
            "tier counts follow the roster: common " + counts[BestiaryBannerTier.Common] + ", rare " + counts[BestiaryBannerTier.Rare]
            + ", elite " + counts[BestiaryBannerTier.Elite] + ", lair " + counts[BestiaryBannerTier.Lair]);
        // 家族表里的家族（含巢穴主）都在旗帜表里，没有漏发的敌对家族。
        foreach (BestiaryFamily family in catalog.Families)
            Check(seen.Contains(family.Id), "catalog family has a banner: " + family.Id);
        Check(BestiaryItemIds.Banner("gz_critter_sparrow") == 0, "critters have no banner item");
    }

    private static void BannerLitBoundaries()
    {
        foreach (int t in new[] { 50, 25, 10, 5 })
        {
            Check(!BestiaryBannerRules.IsLit(t - 1, t), "one short of " + t + " is not lit");
            Check(BestiaryBannerRules.IsLit(t, t), "exactly " + t + " lights");
            Check(BestiaryBannerRules.IsLit(t + 1, t), "past " + t + " stays lit");
            Check(!BestiaryBannerRules.ShouldIssue(t - 1, t, false), "no banner one short of " + t);
            Check(BestiaryBannerRules.ShouldIssue(t, t, false), "banner issued at " + t);
            Check(!BestiaryBannerRules.ShouldIssue(t, t, true) && !BestiaryBannerRules.ShouldIssue(t + 7, t, true), "issued once only at " + t);
        }
        Check(!BestiaryBannerRules.IsLit(0, 0) && !BestiaryBannerRules.IsLit(1000, 0), "threshold 0 never lights");
        Check(!BestiaryBannerRules.IsLit(-5, 5), "negative kills do not light");
    }

    /// <summary>门槛按本体 + 岚染合计：经生产记账规则记出来的 Kills 就是合计；只记岚染那一列不算点亮的依据。</summary>
    private static void BannerCombinedKillsLight()
    {
        BestiarySaveData d = BestiarySaveCodec.CreateDefault();
        int rare = BestiaryBannerRules.Threshold(BestiaryBannerTier.Rare);
        for (int i = 0; i < rare - 2; i++) BestiaryLedgerRules.RecordKill(d, "gz_golden_duck", false, BestiarySlot.Rare, 3);
        BestiaryLedgerRules.RecordKill(d, "gz_golden_duck", true, BestiarySlot.Rare, 3);
        Check(BestiaryLedgerRules.Kills(d, "gz_golden_duck") == rare - 1 && !BestiaryBannerRules.IsLit(BestiaryLedgerRules.Kills(d, "gz_golden_duck"), rare),
            "8 base + 1 storm = 9 of 10, not lit");
        BestiaryLedgerRules.RecordKill(d, "gz_golden_duck", true, BestiarySlot.Rare, 3);
        Check(BestiaryLedgerRules.Kills(d, "gz_golden_duck") == rare && BestiaryBannerRules.IsLit(BestiaryLedgerRules.Kills(d, "gz_golden_duck"), rare),
            "a storm kill completes the combined count");
        Check(BestiaryLedgerRules.StormKills(d, "gz_golden_duck") == 2 && !BestiaryBannerRules.IsLit(BestiaryLedgerRules.StormKills(d, "gz_golden_duck"), rare),
            "storm column alone is not the lighting count");
        // 岚化巢穴主记在本体 id 下：5 只岚化就点亮巢穴主旗。
        int lair = BestiaryBannerRules.Threshold(BestiaryBannerTier.Lair);
        for (int i = 0; i < lair - 1; i++) BestiaryLedgerRules.RecordKill(d, "gz_lair_rustslime", true, BestiarySlot.Lair, 3);
        Check(!BestiaryBannerRules.IsLit(BestiaryLedgerRules.Kills(d, "gz_lair_rustslime"), lair), "4 stormbound lair bosses: not lit");
        BestiaryLedgerRules.RecordKill(d, "gz_lair_rustslime", true, BestiarySlot.Lair, 3);
        Check(BestiaryBannerRules.IsLit(BestiaryLedgerRules.Kills(d, "gz_lair_rustslime"), lair), "5 stormbound lair bosses light the lair banner");
        // 已发记在 BannersIssued：发过就不再发。
        d.BannersIssued.Add("gz_golden_duck");
        Check(!BestiaryBannerRules.ShouldIssue(BestiaryLedgerRules.Kills(d, "gz_golden_duck"), rare, d.BannersIssued.Contains("gz_golden_duck")),
            "issued banner is not issued again");
        Check(BestiaryBannerRules.ShouldIssue(BestiaryLedgerRules.Kills(d, "gz_lair_rustslime"), lair, d.BannersIssued.Contains("gz_lair_rustslime")),
            "another lit family still gets its banner");
        // 存档往返后判据不变（读档不会让已发的再发）。
        BestiarySaveData back = BestiarySaveCodec.Decode(BestiarySaveCodec.Encode(d));
        Check(back != null && back.BannersIssued.Contains("gz_golden_duck") && BestiaryLedgerRules.Kills(back, "gz_golden_duck") == rare,
            "issued mark and combined kills survive a save round trip");
    }

    private static void BannerBonusScales()
    {
        Check(Math.Abs(BestiaryBannerRules.DamageDealtMultiplier - 1.15f) < 1e-6f && Math.Abs(BestiaryBannerRules.DamageTakenMultiplier - 0.90f) < 1e-6f,
            "bonus is +15% dealt / -10% taken");
        Check(BestiaryBannerRules.DealtScale(true, true) == BestiaryBannerRules.DamageDealtMultiplier, "player hits a lit family harder");
        Check(BestiaryBannerRules.DealtScale(true, false) == 1f, "unlit family takes normal damage");
        Check(BestiaryBannerRules.DealtScale(false, true) == 1f, "only the main character gets the bonus (companions and monsters do not)");
        Check(BestiaryBannerRules.TakenScale(true, true) == BestiaryBannerRules.DamageTakenMultiplier, "lit family hits the player softer");
        Check(BestiaryBannerRules.TakenScale(true, false) == 1f, "unlit family hits normally");
        Check(BestiaryBannerRules.TakenScale(false, true) == 1f, "lit family hitting someone else is unchanged");
    }

    private static void BannerProgressText()
    {
        Check(BestiaryBannerRules.ProgressText(0, 50, true) == "0 / 50", "zero kills");
        Check(BestiaryBannerRules.ProgressText(49, 50, true) == "49 / 50", "one short is plain");
        Check(BestiaryBannerRules.ProgressText(50, 50, true) == "50 / 50 · 已点亮", "lit (zh)");
        Check(BestiaryBannerRules.ProgressText(11, 10, false) == "11 / 10 · Earned", "lit (en), past the threshold");
        Check(BestiaryBannerRules.ProgressText(-3, 5, false) == "0 / 5", "negative kills shown as 0");
        Check(BestiaryBannerRules.ProgressText(7, 0, true) == "—" && BestiaryBannerRules.ProgressText(7, 0, false) == "—", "no banner shows a dash");
    }

    private static void BannerGiftTable()
    {
        int ding = 0, yu = 0, both = 0;
        for (int i = 0; i < BestiaryItemIds.BannerCount; i++)
        {
            string id = BestiaryItemIds.Key(BestiaryItemIds.BannerFirst + i).Substring("Banner_".Length);
            BestiaryBannerGiftee who = BestiaryBannerRules.GifteeOf(id);
            Check(who != BestiaryBannerGiftee.None, "every banner has someone who loves it: " + id);
            bool d = BestiaryBannerRules.IsLikedBy(id, BestiaryBannerRules.DingdangNpcId), y = BestiaryBannerRules.IsLikedBy(id, BestiaryBannerRules.YuZhiNpcId);
            Check(d == ((who & BestiaryBannerGiftee.Dingdang) != 0) && y == ((who & BestiaryBannerGiftee.YuZhi) != 0), "IsLikedBy follows GifteeOf: " + id);
            if (d && y) both++;
            else if (d) ding++;
            else if (y) yu++;
            Check(!BestiaryBannerRules.IsLikedBy(id, "courier_awen") && !BestiaryBannerRules.IsLikedBy(id, null), "nobody else is listed: " + id);
        }
        // 叮当：零号区、仓库区、末班编组站、J-Lab、风暴区各 10 面；羽织：农场镇、潮闸镇、37 号各 10 面加天空岛 7 面；风痕与斥候两位都喜欢。
        Check(ding == 50 && yu == 37 && both == 2, "gift split dingdang " + ding + " / yu zhi " + yu + " / both " + both);
        Check(BestiaryBannerRules.GifteeOf("all_windscar") == (BestiaryBannerGiftee.Dingdang | BestiaryBannerGiftee.YuZhi)
              && BestiaryBannerRules.GifteeOf("all_scout_drone") == (BestiaryBannerGiftee.Dingdang | BestiaryBannerGiftee.YuZhi), "shared banners");
        Check(BestiaryBannerRules.GifteeOf("gz_golden_duck") == BestiaryBannerGiftee.Dingdang && BestiaryBannerRules.GifteeOf("ls_switchman") == BestiaryBannerGiftee.Dingdang
              && BestiaryBannerRules.GifteeOf("fm_beekeeper") == BestiaryBannerGiftee.YuZhi && BestiaryBannerRules.GifteeOf("si_lair_floatstone") == BestiaryBannerGiftee.YuZhi,
            "former Awen biomes are re-homed (gz / ls to Dingdang, fm to Yu Zhi)");
        Check(BestiaryBannerRules.GifteeOf("gz_critter_sparrow") == BestiaryBannerGiftee.None && BestiaryBannerRules.GifteeOf("xx_thing") == BestiaryBannerGiftee.None
              && BestiaryBannerRules.GifteeOf(null) == BestiaryBannerGiftee.None, "critters and unknown prefixes have no giftee");
    }
}
