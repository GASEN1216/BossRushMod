// ============================================================================
// MapBossRules.cs - 地图版 Boss 的纯判据：专属掉落统一结算与每日上限、岚潮后加强表、技能伤害保险
// ============================================================================
// 计划 6.11、第 7 节，名册与经济表 3.4：
//   统一结算  进地图的龙裔遗族、焚天龙皇、幽灵女巫，和钓出来的冠军之影，专属掉落只走一个入口（BestiaryMapBossLoot.Settle）。
//             按稳定 Boss id 记「上次成功发奖的游戏日」：今天发过就不掷专属表；掷了没出不记，当天还能再掷；专属物真的进了尸体箱才记。
//             没出专属物（今天发过或掷空）的那一次只给常规战利品（官方尸体箱照旧）加 3 个岚晶。
//             蚀日花冠已发布，掉落照旧，岚潮后另加 3 个岚晶（不进每日上限）。
//   加强表    只有岚潮后才出现在地图里的四只（2026-12-22 起原来就在的敌人不再加强）：逐只定的常量，再乘「岚潮生命系数」StormSurgeTuning.LifeFactor。
//             只对正常出击里、岚潮后的那一只生效；竞技场、各模式、征程里的同名 Boss 不动（成就照原数值）。
//   技能伤害  ×2，套单次保险（只压加上去的部分，6.1）：每一下按 6 级甲过甲后的伤害算。冠军之影上限是主角基础生命的一半；
//             龙裔遗族、焚天龙皇、幽灵女巫 2026-12-22 起放宽到 28，重招在地图里两下打死人（owner 定）。必杀按生命上限算好，不再放大。
// 本文件不引用 UnityEngine（夹具 BestiaryRules 直接编译）。
// ============================================================================

using System;

namespace BossRush
{
    /// <summary>一次地图版 Boss 倒下的结算结论。</summary>
    internal enum MapBossLootOutcome
    {
        /// <summary>不是要结算专属掉落的 Boss（花冠：只看岚晶）。</summary>
        None = 0,
        /// <summary>掷中专属表，专属物放进尸体箱、记下今天发过。</summary>
        Exclusive,
        /// <summary>今天还没发过，但这一掷没出（女巫 50%）：不记，当天还能再掷。</summary>
        Missed,
        /// <summary>今天已经发过：不掷专属表。</summary>
        AlreadyToday,
    }

    /// <summary>加强表的一行：岚潮后地图里的目标生命（绝对值）。</summary>
    internal struct MapBossBuffRow
    {
        internal string BossId;
        internal float Life;

        internal MapBossBuffRow(string bossId, float life)
        {
            BossId = bossId;
            Life = life;
        }
    }

    internal static class MapBossRules
    {
        // ---------------- 统一结算与每日上限 ----------------

        /// <summary>没出专属物的那一次给的岚晶数（名册 3.4「当天再打只掉常规战利品和岚晶 3 个」）；花冠岚潮后同数。</summary>
        internal const int ConsolationCrystals = 3;

        /// <summary>要走统一结算（每日上限）的四只。</summary>
        internal static bool HasExclusiveTable(string bossId)
        {
            return bossId == MapBossIds.DragonDescendant || bossId == MapBossIds.DragonKing
                || bossId == MapBossIds.PhantomWitch || bossId == MapBossIds.SandstormChampion;
        }

        /// <summary>
        /// 结论：今天发过 → AlreadyToday；没发过且掷出了专属物（rolledTypeId &gt; 0）→ Exclusive；掷空 → Missed。
        /// 不在四只里的 → None。rolledTypeId 由调用方按 BossRush 里那张表掷（女巫 50%、龙裔 / 龙皇必出一件、冠军之影必出星阙）。
        /// </summary>
        internal static MapBossLootOutcome Settle(string bossId, bool rewardedToday, int rolledTypeId)
        {
            if (!HasExclusiveTable(bossId)) return MapBossLootOutcome.None;
            if (rewardedToday) return MapBossLootOutcome.AlreadyToday;
            return rolledTypeId > 0 ? MapBossLootOutcome.Exclusive : MapBossLootOutcome.Missed;
        }

        /// <summary>只有专属物真的掉出来（放进了尸体箱）才记「今天发过」。</summary>
        internal static bool Records(MapBossLootOutcome outcome, bool delivered)
        {
            return outcome == MapBossLootOutcome.Exclusive && delivered;
        }

        /// <summary>
        /// 给几个岚晶：这一次没出专属物（今天发过、掷空、或掷中却没放进去）给 3 个；出了专属物不给。
        /// 花冠（None）岚潮后另加 3 个，翻转前不给；其余不在表里的 Boss 不给。
        /// </summary>
        internal static int CrystalsFor(string bossId, MapBossLootOutcome outcome, bool delivered, bool afterFlip)
        {
            if (bossId == MapBossIds.EclipseBloom) return afterFlip ? ConsolationCrystals : 0;
            if (!HasExclusiveTable(bossId)) return 0;
            return Records(outcome, delivered) ? 0 : ConsolationCrystals;
        }

        /// <summary>
        /// 掷专属表要不要掷：女巫按 BossRush 原有的额外掉落概率（PhantomWitchScytheBossDropHandler.ExtraDropChance，0.5）掷；
        /// 龙裔、龙皇、冠军之影在 BossRush 里必出一件，不另掷「出不出」。
        /// </summary>
        internal static bool ExclusiveDrops(string bossId, float witchChance, float roll)
        {
            if (bossId == MapBossIds.PhantomWitch) return roll < witchChance;
            return HasExclusiveTable(bossId);
        }

        // ---------------- 加强表（计划 6.11 的表，照抄成常量） ----------------

        internal static readonly MapBossBuffRow[] BuffTable =
        {
            new MapBossBuffRow(MapBossIds.DragonDescendant, 7500f),
            new MapBossBuffRow(MapBossIds.DragonKing, 22000f),
            new MapBossBuffRow(MapBossIds.PhantomWitch, 18000f),
            new MapBossBuffRow(MapBossIds.SandstormChampion, 20000f),
        };

        internal static bool TryRow(string bossId, out MapBossBuffRow row)
        {
            for (int i = 0; i < BuffTable.Length; i++)
            {
                if (!string.Equals(BuffTable[i].BossId, bossId, StringComparison.Ordinal)) continue;
                row = BuffTable[i];
                return true;
            }
            row = default(MapBossBuffRow);
            return false;
        }

        /// <summary>岚潮后的目标生命：表里的数 × 岚潮生命系数。表里没有或输入不合法返回 currentLife。</summary>
        internal static float TargetLife(string bossId, float currentLife, float lifeFactor)
        {
            MapBossBuffRow row;
            if (!TryRow(bossId, out row) || !(currentLife > 0f)) return currentLife;
            float factor = lifeFactor > 0f && !float.IsInfinity(lifeFactor) ? lifeFactor : 1f;
            return row.Life * factor;
        }

        /// <summary>写到这只角色的生命倍数（目标 ÷ 现值；ScaleHealth 乘 BaseValue）。</summary>
        internal static float LifeMultiplier(string bossId, float currentLife, float lifeFactor)
        {
            if (!(currentLife > 0f)) return 1f;
            return TargetLife(bossId, currentLife, lifeFactor) / currentLife;
        }

        // ---------------- 技能伤害 ×2 与单次保险 ----------------

        /// <summary>岚潮后地图版的技能伤害倍数。</summary>
        internal const float SkillDamageFactor = 2f;

        /// <summary>
        /// 一下技能伤害的实际倍数：按 6 级甲（StormSurgeRules.PlayerArmor）过甲后的伤害套 StormSurgeRules.InsuredMultiplier，
        /// 加上去的部分最多补到 cap，原本就超过的不再加、也不减。ignoreArmor 的那一下不扣甲。
        /// </summary>
        internal static float SkillHitMultiplier(float damage, float armorPiercing, bool ignoreArmor, float cap)
        {
            if (!(damage > 0f)) return 1f;
            float afterArmor = damage * (ignoreArmor ? 1f : StormSurgeRules.ArmorFactor(StormSurgeRules.PlayerArmor, armorPiercing));
            // InsuredMultiplier 按 InsuranceCap 量「一份伤害」：上限放宽几倍，就当这一下轻几倍
            return StormSurgeRules.InsuredMultiplier(1f, SkillDamageFactor, afterArmor * StormSurgeRules.InsuranceCap / Math.Max(1f, cap));
        }

        /// <summary>这只 Boss 一下技能过甲后最多加到多少：三只自定义 Boss 28（重招两下打死人），冠军之影 20。</summary>
        internal static float SkillCapFor(string bossId)
        {
            return bossId == MapBossIds.DragonDescendant || bossId == MapBossIds.DragonKing || bossId == MapBossIds.PhantomWitch
                ? BossSignatureRules.MapSkillCap : StormSurgeRules.InsuranceCap;
        }
    }
}
