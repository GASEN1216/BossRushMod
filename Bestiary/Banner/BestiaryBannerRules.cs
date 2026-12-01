// ============================================================================
// BestiaryBannerRules.cs - 百兽志旗帜的纯判据（计划 6.5、名册与经济表 2.5）
// ============================================================================
// 只放纯函数与常量，不碰 Unity、不读存档；运行时在 BestiaryBanners.cs，夹具 tests/fixtures/BestiaryRules 直接编进来跑。
// 门槛只看「本体 + 岚染」合计击杀（BestiaryLedger.Kills，存档里本来就是合计）：普通 50、精英 25、稀有 10、巢穴主 5；
//   夜行、天气家族按普通；拟态和斥候无人机按稀有；赤月夜家族和风痕按精英；小动物不发旗帜。
//   拟态、赤月夜、风痕、斥候还没进家族表时也照 id 认档，数据表补上后档位不变。
// 加成：点亮后主角打这个家族 ×1.15，被这个家族打 ×0.9；只算主角本人（计划没写随从，随从不吃）。
// 最爱礼物：按群系分给叮当与羽织（两位都有好感与送礼系统）；名册原写阿稳的零号区、末班编组站、农场镇
//   因快递员没有好感系统，改分给背景相近的一位（交付说明列为偏差，等 owner 拍板）。风痕、斥候两位都喜欢。
// ============================================================================

using System;

namespace BossRush
{
    /// <summary>旗帜的门槛档位；None 表示不发旗帜（小动物、不认识的 id）。</summary>
    internal enum BestiaryBannerTier
    {
        None,
        Common,
        Elite,
        Rare,
        Lair,
    }

    /// <summary>喜欢这面旗的 NPC（可以两位都喜欢）。</summary>
    [Flags]
    internal enum BestiaryBannerGiftee
    {
        None = 0,
        Dingdang = 1,
        YuZhi = 2,
    }

    internal static class BestiaryBannerRules
    {
        #region 纯判据

        internal const int CommonThreshold = 50;
        internal const int EliteThreshold = 25;
        internal const int RareThreshold = 10;
        internal const int LairThreshold = 5;

        /// <summary>点亮后主角对这个家族造成的伤害倍率。</summary>
        internal const float DamageDealtMultiplier = 1.15f;
        /// <summary>点亮后主角受到这个家族的伤害倍率。</summary>
        internal const float DamageTakenMultiplier = 0.90f;

        /// <summary>
        /// 送一面旗给喜欢它的 NPC 加多少好感：照收集品「LikedBy」按品质给的那张表，旗帜是 4 档，同档 100（一级）。
        /// </summary>
        internal const int GiftAffinity = 100;

        /// <summary>叮当、羽织的 NPC id（与 GoblinAffinityConfig.NPC_ID、NurseAffinityConfig.NPC_ID 一致，BestiaryBannerGuard 核）。</summary>
        internal const string DingdangNpcId = "goblin_dingdang";
        internal const string YuZhiNpcId = "nurse_yuzhi";

        private const string StormSuffix = "_storm";

        /// <summary>
        /// 家族的旗帜档位。inCatalog / slot 是家族表里的槽位（不在表里时 inCatalog = false）。
        /// 先按 id 认特殊家族（小动物、拟态、赤月夜、巢穴主、风痕、斥候），其余按槽位。
        /// </summary>
        internal static BestiaryBannerTier TierOf(string familyId, bool inCatalog, BestiarySlot slot)
        {
            if (string.IsNullOrEmpty(familyId) || familyId.EndsWith(StormSuffix, StringComparison.Ordinal)) return BestiaryBannerTier.None;
            if (familyId.IndexOf("_critter_", StringComparison.Ordinal) >= 0) return BestiaryBannerTier.None;
            if (familyId == "all_scout_drone" || familyId.EndsWith("_mimic", StringComparison.Ordinal)) return BestiaryBannerTier.Rare;
            if (familyId == "all_windscar" || familyId.IndexOf("_redmoon_", StringComparison.Ordinal) >= 0) return BestiaryBannerTier.Elite;
            if (familyId.IndexOf("_lair_", StringComparison.Ordinal) >= 0) return BestiaryBannerTier.Lair;
            if (!inCatalog) return BestiaryBannerTier.None;
            switch (slot)
            {
                case BestiarySlot.Common:
                case BestiarySlot.Night:
                case BestiarySlot.Weather:
                    return BestiaryBannerTier.Common;
                case BestiarySlot.Rare: return BestiaryBannerTier.Rare;
                case BestiarySlot.Elite: return BestiaryBannerTier.Elite;
                case BestiarySlot.Lair: return BestiaryBannerTier.Lair;
            }
            return BestiaryBannerTier.None;
        }

        /// <summary>档位对应的击杀门槛；不发旗帜为 0。</summary>
        internal static int Threshold(BestiaryBannerTier tier)
        {
            switch (tier)
            {
                case BestiaryBannerTier.Common: return CommonThreshold;
                case BestiaryBannerTier.Elite: return EliteThreshold;
                case BestiaryBannerTier.Rare: return RareThreshold;
                case BestiaryBannerTier.Lair: return LairThreshold;
            }
            return 0;
        }

        /// <summary>合计击杀到门槛就点亮；门槛 0（不发旗帜）永远不亮。</summary>
        internal static bool IsLit(int combinedKills, int threshold)
        {
            return threshold > 0 && combinedKills >= threshold;
        }

        /// <summary>点亮了、还没发过，就该发一面。</summary>
        internal static bool ShouldIssue(int combinedKills, int threshold, bool alreadyIssued)
        {
            return !alreadyIssued && IsLit(combinedKills, threshold);
        }

        /// <summary>主角打成员：成员家族点亮了乘 1.15，否则 1。</summary>
        internal static float DealtScale(bool attackerIsMainCharacter, bool victimFamilyLit)
        {
            return attackerIsMainCharacter && victimFamilyLit ? DamageDealtMultiplier : 1f;
        }

        /// <summary>成员打主角：成员家族点亮了乘 0.9，否则 1。</summary>
        internal static float TakenScale(bool victimIsMainCharacter, bool attackerFamilyLit)
        {
            return victimIsMainCharacter && attackerFamilyLit ? DamageTakenMultiplier : 1f;
        }

        /// <summary>页签「旗帜」一行：「12 / 50」，到了门槛加「· 已点亮」；不发旗帜的家族为「—」。</summary>
        internal static string ProgressText(int combinedKills, int threshold, bool zh)
        {
            if (threshold <= 0) return "—";
            int kills = combinedKills < 0 ? 0 : combinedKills;
            string line = kills + " / " + threshold;
            if (!IsLit(kills, threshold)) return line;
            return line + (zh ? " · 已点亮" : " · Earned");
        }

        /// <summary>这面旗谁最喜欢：按群系前缀分，风痕与斥候两位都喜欢；小动物、不认识的 id 没人。</summary>
        internal static BestiaryBannerGiftee GifteeOf(string familyId)
        {
            if (string.IsNullOrEmpty(familyId) || familyId.IndexOf("_critter_", StringComparison.Ordinal) >= 0) return BestiaryBannerGiftee.None;
            if (familyId == "all_windscar" || familyId == "all_scout_drone") return BestiaryBannerGiftee.Dingdang | BestiaryBannerGiftee.YuZhi;
            int cut = familyId.IndexOf('_');
            string prefix = cut > 0 ? familyId.Substring(0, cut) : familyId;
            switch (prefix)
            {
                // 叮当（机械和电）：仓库区、J-Lab、风暴区，加上废料堆的零号区与铁路的末班编组站。
                case "gz":
                case "wh":
                case "ls":
                case "jl":
                case "sz":
                    return BestiaryBannerGiftee.Dingdang;
                // 羽织（水边、雪地和高处）：潮闸镇、37 号、天空岛，加上田间的农场镇。
                case "fm":
                case "tg":
                case "ta":
                case "si":
                    return BestiaryBannerGiftee.YuZhi;
            }
            return BestiaryBannerGiftee.None;
        }

        /// <summary>npcId 是否最喜欢这面旗。</summary>
        internal static bool IsLikedBy(string familyId, string npcId)
        {
            BestiaryBannerGiftee who = GifteeOf(familyId);
            if (npcId == DingdangNpcId) return (who & BestiaryBannerGiftee.Dingdang) != 0;
            if (npcId == YuZhiNpcId) return (who & BestiaryBannerGiftee.YuZhi) != 0;
            return false;
        }

        #endregion
    }
}
