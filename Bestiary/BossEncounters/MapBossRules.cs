// ============================================================================
// MapBossRules.cs - 地图版 Boss 的纯判据：专属掉落统一结算与每日上限、岚潮后加强表、技能伤害保险、地图版与竞技场版之分
// ============================================================================
// 计划 6.11、第 7 节，名册与经济表 3.4：
//   统一结算  进地图的龙裔遗族、焚天龙皇、幽灵女巫，和钓出来的冠军之影，专属掉落只走一个入口（BestiaryMapBossLoot.Settle）。
//             按稳定 Boss id 记「上次成功发奖的游戏日」：今天发过就不掷专属表；掷了没出不记，当天还能再掷；专属物真的进了尸体箱才记。
//             没出专属物（今天发过或掷空）的那一次只给常规战利品（官方尸体箱照旧）加 3 个岚晶。
//             蚀日花冠已发布，掉落照旧，岚潮后另加 3 个岚晶（不进每日上限）。
//   加强表    逐只定的常量（按击杀秒数挑的起始值，没有公式），再乘「岚潮生命系数」StormSurgeTuning.LifeFactor。
//             只对正常出击里、岚潮后的那一只生效；竞技场、各模式、征程里的同名 Boss 不动（成就照原数值）。
//   技能伤害  ×2，套「单次不超过主角基础生命一半」的保险（只压加上去的部分，6.1）：每一下按 6 级甲过甲后的伤害算。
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

    /// <summary>加强表的一行：Life 大于 0 时是目标生命（绝对值），否则按 LifeFactor 乘它此刻的生命。</summary>
    internal struct MapBossBuffRow
    {
        internal string BossId;
        internal float Life;
        internal float LifeFactor;

        internal MapBossBuffRow(string bossId, float life, float lifeFactor)
        {
            BossId = bossId;
            Life = life;
            LifeFactor = lifeFactor;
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

        // ---------------- 地图版与竞技场版 ----------------

        /// <summary>
        /// 这只该不该按地图版处理（加强、统一结算）：是地图遭遇登记的实例（生成时打了标记），世界已翻转（开图快照），
        /// 而且在正常出击里（官方图或三张 Mod 图）、没有任何 BossRush 模式占着地图。竞技场、各模式、征程里的同名 Boss 不满足第一条。
        /// </summary>
        internal static bool ShouldBuff(bool mapInstance, bool afterFlip, bool normalRaid)
        {
            return mapInstance && afterFlip && normalRaid;
        }

        // ---------------- 加强表（计划 6.11 的表，照抄成常量） ----------------

        /// <summary>
        /// 本 Mod 自己的头目（天空岛、望月川）岚潮后的生命倍数。它们有 1000 的生命下限，原血比官方头目（200–800）高得多，
        /// 照当时官方的 ×30 会到三五万（2026-12-18 owner：「改成 ×14」），乘出来约 14000–25000。
        /// 2026-12-20 官方 Boss 也改成 ×14（StormSurgeRules.BossHealthFactor），两边同一个倍数，各自留常量。
        /// </summary>
        internal const float ModHeadHealthFactor = 14f;

        /// <summary>
        /// 死亡亡魂：你死时的生命上限（四五十）× 30，约 1300。原先借官方 Boss 的倍数；2026-12-20 官方 Boss 改 ×14 时它不跟着改，单独留 ×30。
        /// </summary>
        internal const float DeathWraithHealthFactor = 30f;

        internal static readonly MapBossBuffRow[] BuffTable =
        {
            new MapBossBuffRow(MapBossIds.DragonDescendant, 7500f, 0f),
            new MapBossBuffRow(MapBossIds.DragonKing, 22000f, 0f),
            new MapBossBuffRow(MapBossIds.PhantomWitch, 18000f, 0f),
            new MapBossBuffRow(MapBossIds.EclipseBloom, 26000f, 0f),
            new MapBossBuffRow(MapBossIds.SandstormChampion, 40000f, 0f),
            new MapBossBuffRow(MapBossIds.SkyIslandStorm, 42000f, 0f),
            new MapBossBuffRow(MapBossIds.TidegateHead, 18000f, 0f),
            new MapBossBuffRow(MapBossIds.LastShiftChief, 14000f, 0f),
            // 望月川具名头目：和天空岛头目同一个倍数（2026-12-18 owner 拍板 ×30 → ×14）。原血 1000–1800，卫队长 25200、五位大头目 19600–22400、其余 14000。
            new MapBossBuffRow(MapBossIds.MoonwatchCaptain, 0f, ModHeadHealthFactor),
            new MapBossBuffRow(MapBossIds.MoonwatchBaitouweng, 0f, ModHeadHealthFactor),
            new MapBossBuffRow(MapBossIds.MoonwatchLasso, 0f, ModHeadHealthFactor),
            new MapBossBuffRow(MapBossIds.MoonwatchZuodihu, 0f, ModHeadHealthFactor),
            new MapBossBuffRow(MapBossIds.MoonwatchJinlaba, 0f, ModHeadHealthFactor),
            new MapBossBuffRow(MapBossIds.MoonwatchWangshu, 0f, ModHeadHealthFactor),
            new MapBossBuffRow(MapBossIds.MoonwatchTailer, 0f, ModHeadHealthFactor),
            new MapBossBuffRow(MapBossIds.MoonwatchBlaster, 0f, ModHeadHealthFactor),
            new MapBossBuffRow(MapBossIds.MoonwatchSawyer, 0f, ModHeadHealthFactor),
            new MapBossBuffRow(MapBossIds.MoonwatchWhistler, 0f, ModHeadHealthFactor),
            new MapBossBuffRow(MapBossIds.MoonwatchRoofcat, 0f, ModHeadHealthFactor),
            new MapBossBuffRow(MapBossIds.MoonwatchPawnbroker, 0f, ModHeadHealthFactor),
            new MapBossBuffRow(MapBossIds.MoonwatchWirer, 0f, ModHeadHealthFactor),
            new MapBossBuffRow(MapBossIds.MoonwatchBusdriver, 0f, ModHeadHealthFactor),
            new MapBossBuffRow(MapBossIds.MoonwatchTowerscope, 0f, ModHeadHealthFactor),
            new MapBossBuffRow(MapBossIds.MoonwatchSignalman, 0f, ModHeadHealthFactor),
            // 贪婪宝箱怪 900 + 每喂一次 300 → 9000 + 每喂一次 3000：整条公式乘 10。
            new MapBossBuffRow(MapBossIds.GreedyMimic, 0f, 10f),
            // 亡魂：你死时的生命上限（四五十）× 30，约 1300（DeathWraithHealthFactor，不跟官方 Boss 的 ×14）。
            new MapBossBuffRow(MapBossIds.DeathWraith, 0f, DeathWraithHealthFactor),
            // 天空岛头目与岛主（望月川地盘头目也走这一行）：专属 Boss 的生命下限 1000 起 × 14，约 14000。
            new MapBossBuffRow(MapBossIds.SkyIslandHead, 0f, ModHeadHealthFactor),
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

        /// <summary>岚潮后的目标生命：表里写死的数（或按倍数乘它此刻的生命）× 岚潮生命系数。表里没有或输入不合法返回 currentLife。</summary>
        internal static float TargetLife(string bossId, float currentLife, float lifeFactor)
        {
            MapBossBuffRow row;
            if (!TryRow(bossId, out row) || !(currentLife > 0f)) return currentLife;
            float factor = lifeFactor > 0f && !float.IsInfinity(lifeFactor) ? lifeFactor : 1f;
            float target = row.Life > 0f ? row.Life : currentLife * (row.LifeFactor > 0f ? row.LifeFactor : 1f);
            return target * factor;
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
        /// 加上去的部分最多补到主角基础生命的一半（20），原本就超过的不再加、也不减。ignoreArmor 的那一下不扣甲。
        /// </summary>
        internal static float SkillHitMultiplier(float damage, float armorPiercing, bool ignoreArmor)
        {
            if (!(damage > 0f)) return 1f;
            float afterArmor = damage * (ignoreArmor ? 1f : StormSurgeRules.ArmorFactor(StormSurgeRules.PlayerArmor, armorPiercing));
            return StormSurgeRules.InsuredMultiplier(1f, SkillDamageFactor, afterArmor);
        }
    }
}
