// ============================================================================
// BestiaryDropRules.cs - 百兽志材料、岚晶、蓝图、生肉的掉落判据（纯规则，夹具 tests/fixtures/BestiaryItems 整份编译）
// ============================================================================
// 唯一事实源：名册与经济表 3.2（掉落）、2.4（蓝图掉法）、2.6（小动物）与计划 6.4。只用基础类型，随机数由调用方给（每次取一个 [0,1) 的数）。
//   普通家族：普通材料 1 份 60%；夜行、天气：时令材料 1 份 70%；稀有、拟态：稀有材料 1 份必掉；
//   精英：普通 2 + 时令 1 必掉；赤月夜家族（没分裂的那只）：时令 1 必掉；斥候无人机：本图稀有 1，岚潮后另加岚晶 1；
//   巢穴主：巢穴核 2（录入本群系巢穴蓝图后 3）+ 巢穴蓝图（第一次打倒必掉，没录入前每次 25%，录入后不掉）；
//   岚化巢穴主：巢穴核 4 + 岚晶 15 + 岚化蓝图（第一次打倒岚化巢穴主必掉，没录入前 25%）；没录入巢穴蓝图时另掉巢穴蓝图（同样掉法）；
//   岚染变种：本体那份照掉，另加本群系岚染材料 1 份 60% 与岚晶 1 个必掉；没岚染的本体岚潮后也只掉本体那份（2026-12-22）；
//   沾上岚染的原版敌人与守备队员：岚晶 1 个必掉，别的杂兵不掉；风痕：岚晶 3 个；小动物：生肉 1 块，金色的另掉金毛团 1 个；兽潮打完：巢穴核 1 + 普通 10 + 时令 5。
//   爆头击杀多掉 1 份，只对普通材料和时令材料生效（份数为 0 的那一行不加；精英加在普通材料那一行，一只只多 1 份）。
//   分裂、召唤、蛋里孵出来的不掉东西（调用方不调）。岚化首领的岚晶数 N 按公式 StormedBossCrystals。
// ============================================================================

using System;
using System.Collections.Generic;

namespace BossRush
{
    /// <summary>谁倒下（决定掉落表的哪一行）。</summary>
    internal enum BestiaryDropSource
    {
        None = 0,
        Common,
        Night,
        Weather,
        Rare,
        Mimic,
        Elite,
        RedMoon,
        ScoutDrone,
        Lair,
        StormLair,
        Windscar,
        Critter,
        StormGuard,
        HordeReward,
    }

    /// <summary>掉一样东西：TypeID 与数量。</summary>
    internal struct BestiaryDrop
    {
        internal int TypeId;
        internal int Count;

        internal BestiaryDrop(int typeId, int count)
        {
            TypeId = typeId;
            Count = count;
        }
    }

    /// <summary>算一次掉落要的状态。蓝图那几项按本存档的事实填（P1 的百兽志键），岚潮按世界阶段填。</summary>
    internal struct BestiaryDropContext
    {
        internal BestiaryDropSource Source;
        /// <summary>群系下标（BestiaryItemIds.BiomePrefixes）；风痕、沾岚染的原版敌人可为 -1。</summary>
        internal int Biome;
        /// <summary>这只是岚染变种（家族 id 带 _storm 的另一套；岚化巢穴主用 Source = StormLair 表示）。</summary>
        internal bool StormVariant;
        /// <summary>世界已翻转（岚潮后）。</summary>
        internal bool AfterFlip;
        internal bool Headshot;
        /// <summary>小动物是金色的。</summary>
        internal bool Golden;
        /// <summary>这是本存档第一次打倒这只巢穴主（本体与岚化各记各的）。</summary>
        internal bool FirstKill;
        internal bool LairBlueprintRecorded;
        internal bool StormBlueprintRecorded;
        /// <summary>岚化巢穴主补掉巢穴蓝图用：本存档第一次打倒「岚化」巢穴主时必掉（与 FirstKill 同值；分开留着便于调用方核）。</summary>
        internal bool FirstStormLairKill;
        /// <summary>岚化巢穴主：最后从哪一面打死的，按位标出那一面对应的装备槽（1 &lt;&lt; Gear*）；不知道是 0。</summary>
        internal int FavoredGear;
    }

    internal static class BestiaryDropRules
    {
        #region 纯判据

        internal const float CommonChance = 0.6f;
        internal const float SeasonalChance = 0.7f;
        internal const float StormMaterialChance = 0.6f;
        internal const float BlueprintRepeatChance = 0.25f;
        internal const int LairCores = 2, LairCoresRecorded = 3, StormLairCores = 4, StormLairCrystals = 15, WindscarCrystals = 3;
        internal const int EliteCommon = 2, EliteSeasonal = 1;
        internal const int HordeCores = 1, HordeCommon = 10, HordeSeasonal = 5;
        /// <summary>弹弓顽童偶尔掉手里那把弹弓（owner 2026-12-02），连同一叠官方木矢 648（弹弓的 ARR 口径，拿到就能打）。</summary>
        internal const string SlingshotFamily = "gz_slingshot_brat";
        internal const float SlingshotChance = 0.08f;
        internal const int WoodArrowTypeId = 648, SlingshotArrows = 12;
        /// <summary>官方 Boss 补偿：每个岚晶抵 800（名册 3.1 / 3.6）。</summary>
        internal const int CrystalValue = 800;

        /// <summary>家族槽位 + 家族 id 的样式 → 掉落行。拟态、赤月夜、巢穴主、风痕、斥候无人机按 id 认（名册 2.5 的命名）。</summary>
        internal static BestiaryDropSource SourceOf(int slot, string familyId)
        {
            if (!string.IsNullOrEmpty(familyId))
            {
                if (familyId == "all_windscar") return BestiaryDropSource.Windscar;
                if (familyId == "all_scout_drone") return BestiaryDropSource.ScoutDrone;
                if (familyId.IndexOf("_mimic", StringComparison.Ordinal) >= 0) return BestiaryDropSource.Mimic;
                if (familyId.IndexOf("_redmoon_", StringComparison.Ordinal) >= 0) return BestiaryDropSource.RedMoon;
                if (familyId.IndexOf("_lair_", StringComparison.Ordinal) >= 0)
                    return familyId.EndsWith("_storm", StringComparison.Ordinal) ? BestiaryDropSource.StormLair : BestiaryDropSource.Lair;
            }
            // BestiarySlot：Common 0、Night 1、Weather 2、Rare 3、Elite 4、Lair 5
            switch (slot)
            {
                case 0: return BestiaryDropSource.Common;
                case 1: return BestiaryDropSource.Night;
                case 2: return BestiaryDropSource.Weather;
                case 3: return BestiaryDropSource.Rare;
                case 4: return BestiaryDropSource.Elite;
                case 5: return BestiaryDropSource.Lair;
                default: return BestiaryDropSource.None;
            }
        }

        /// <summary>家族 id 的群系前缀（gz_ 之类）→ 群系下标；all_ 与不认识的返回 -1。</summary>
        internal static int BiomeOfFamily(string familyId)
        {
            if (string.IsNullOrEmpty(familyId) || familyId.Length < 3 || familyId[2] != '_') return -1;
            return BestiaryItemIds.BiomeIndex(familyId.Substring(0, 2));
        }

        /// <summary>算这一只掉什么，追加到 output（不清空）。roll 每次返回一个 [0,1) 的数，调用次数固定顺序，夹具可复现。</summary>
        internal static void Roll(BestiaryDropContext c, Func<float> roll, List<BestiaryDrop> output)
        {
            if (output == null || roll == null) return;
            int b = c.Biome;
            bool hasBiome = b >= 0 && b < BestiaryItemIds.BiomeCount;
            // 爆头多 1 份：与机制库「击杀方式」同一条规则（BestiaryMechanicJudge.MaterialShares），不另写一份。
            switch (c.Source)
            {
                case BestiaryDropSource.Common:
                    if (hasBiome && roll() < CommonChance) Add(output, BestiaryItemIds.Material(b, BestiaryItemIds.MaterialCommon), BestiaryMechanicJudge.MaterialShares(1, c.Headshot));
                    break;
                case BestiaryDropSource.Night:
                case BestiaryDropSource.Weather:
                    if (hasBiome && roll() < SeasonalChance) Add(output, BestiaryItemIds.Material(b, BestiaryItemIds.MaterialSeasonal), BestiaryMechanicJudge.MaterialShares(1, c.Headshot));
                    break;
                case BestiaryDropSource.Rare:
                case BestiaryDropSource.Mimic:
                    if (hasBiome) Add(output, BestiaryItemIds.Material(b, BestiaryItemIds.MaterialRare), 1);
                    break;
                case BestiaryDropSource.Elite:
                    if (hasBiome)
                    {
                        Add(output, BestiaryItemIds.Material(b, BestiaryItemIds.MaterialCommon), BestiaryMechanicJudge.MaterialShares(EliteCommon, c.Headshot));
                        Add(output, BestiaryItemIds.Material(b, BestiaryItemIds.MaterialSeasonal), EliteSeasonal);
                    }
                    break;
                case BestiaryDropSource.RedMoon:
                    if (hasBiome) Add(output, BestiaryItemIds.Material(b, BestiaryItemIds.MaterialSeasonal), BestiaryMechanicJudge.MaterialShares(1, c.Headshot));
                    break;
                case BestiaryDropSource.ScoutDrone:
                    if (hasBiome) Add(output, BestiaryItemIds.Material(b, BestiaryItemIds.MaterialRare), 1);
                    if (c.AfterFlip) Add(output, BestiaryItemIds.StormCrystal, 1);
                    return;
                case BestiaryDropSource.Lair:
                    if (!hasBiome) return;
                    Add(output, BestiaryItemIds.Material(b, BestiaryItemIds.MaterialLairCore), c.LairBlueprintRecorded ? LairCoresRecorded : LairCores);
                    if (BlueprintDrops(c.FirstKill, c.LairBlueprintRecorded, roll)) Add(output, BestiaryItemIds.Blueprint(b, false), 1);
                    break;
                case BestiaryDropSource.StormLair:
                    if (!hasBiome) return;
                    Add(output, BestiaryItemIds.Material(b, BestiaryItemIds.MaterialLairCore), StormLairCores);
                    Add(output, BestiaryItemIds.StormCrystal, StormLairCrystals);
                    if (BlueprintDrops(c.FirstStormLairKill, c.StormBlueprintRecorded, roll)) Add(output, BestiaryItemIds.Blueprint(b, true), 1);
                    if (BlueprintDrops(c.FirstStormLairKill, c.LairBlueprintRecorded, roll)) Add(output, BestiaryItemIds.Blueprint(b, false), 1);
                    return;
                case BestiaryDropSource.Windscar:
                    Add(output, BestiaryItemIds.StormCrystal, WindscarCrystals);
                    return;
                case BestiaryDropSource.Critter:
                    Add(output, BestiaryItemIds.RawMeat, 1);
                    if (c.Golden) Add(output, BestiaryItemIds.GoldenFluff, 1);
                    return;
                case BestiaryDropSource.StormGuard:
                    if (c.AfterFlip) Add(output, BestiaryItemIds.StormCrystal, 1);
                    return;
                case BestiaryDropSource.HordeReward:
                    if (!hasBiome) return;
                    Add(output, BestiaryItemIds.Material(b, BestiaryItemIds.MaterialLairCore), HordeCores);
                    Add(output, BestiaryItemIds.Material(b, BestiaryItemIds.MaterialCommon), HordeCommon);
                    Add(output, BestiaryItemIds.Material(b, BestiaryItemIds.MaterialSeasonal), HordeSeasonal);
                    return;
                default:
                    return;
            }
            // 百兽志家族（普通到巢穴主）的岚潮附加：岚染变种另加岚染材料 60% 与岚晶 1。没岚染的本体照原样。
            if (c.StormVariant)
            {
                if (hasBiome && roll() < StormMaterialChance) Add(output, BestiaryItemIds.StormMaterial(b), 1);
                Add(output, BestiaryItemIds.StormCrystal, 1);
            }
        }

        /// <summary>岚化巢穴主打死后掉的那一件本图岚染装备：头盔、护甲、武器随机一件，最后打的那一面对应的机会大些。别的来源返回 0。</summary>
        internal static int FinishGear(BestiaryDropContext c, float roll)
        {
            return c.Source == BestiaryDropSource.StormLair ? BestiaryItemIds.Gear(c.Biome, StormBossRules.PickPrize(3, c.FavoredGear, roll), true) : 0;
        }

        /// <summary>这只倒下要不要另掉弹弓（只看家族与一次 roll；分裂、召唤出来的调用方不调）。</summary>
        internal static bool DropsSlingshot(string familyId, float roll)
        {
            return familyId == SlingshotFamily && roll < SlingshotChance;
        }

        /// <summary>蓝图掉法（名册 2.4）：录入后不掉；第一次打倒必掉；之后每次 25%。只在需要掷的时候才消耗一次 roll。</summary>
        internal static bool BlueprintDrops(bool firstKill, bool recorded, Func<float> roll)
        {
            if (recorded) return false;
            if (firstKill) return true;
            return roll() < BlueprintRepeatChance;
        }

        /// <summary>岚化首领补的岚晶：至少 5 颗（专程来打就有得拿），至多 20 颗（岚化巢穴主 15 颗上下）。</summary>
        internal const int StormedBossCrystalsMin = 5, StormedBossCrystalsMax = 20;

        /// <summary>N = ⌈(C − D) ÷ 800⌉，夹在上下限之间；C = 生命 × 0.638 × max(1, (身甲 + 1) ÷ 2)（计划 6.4 经济标尺），D 是它身上原本的掉落价值。</summary>
        internal static int StormedBossCrystals(float health, float bodyArmor, float nativeDropValue)
        {
            float cost = health * 0.638f * Math.Max(1f, (bodyArmor + 1f) / 2f);
            double n = Math.Ceiling((cost - nativeDropValue) / CrystalValue);
            return (int)Math.Max(StormedBossCrystalsMin, Math.Min(StormedBossCrystalsMax, n));
        }

        /// <summary>同一 TypeID 合并数量；份数不大于 0 或 TypeID 为 0 的不加。</summary>
        /// <summary>
        /// 实际落地的掉落合不合这份上下文（F3 全自动打倒一只后核地上的东西）：每种物品的件数落在「掷骰全不中、不爆头」与
        /// 「掷骰全中、爆头」两次结果之间，而且没有范围外的物品；岚化巢穴主另有正好一件本图岚染装备。合规返回 null，否则返回第一条问题。
        /// </summary>
        internal static string CheckObserved(BestiaryDropContext c, IList<BestiaryDrop> observed)
        {
            var min = new List<BestiaryDrop>();
            var max = new List<BestiaryDrop>();
            BestiaryDropContext low = c;
            low.Headshot = false;
            BestiaryDropContext high = c;
            high.Headshot = true;
            Roll(low, delegate { return 0.9999f; }, min);
            Roll(high, delegate { return 0f; }, max);
            var seen = new List<BestiaryDrop>();
            for (int i = 0; observed != null && i < observed.Count; i++) Add(seen, observed[i].TypeId, observed[i].Count);
            if (c.Source == BestiaryDropSource.StormLair)
            {
                int gear = 0;
                for (int i = seen.Count - 1; i >= 0; i--)
                    for (int slot = BestiaryItemIds.GearHead; slot <= BestiaryItemIds.GearWeapon; slot++)
                        if (seen[i].TypeId == BestiaryItemIds.Gear(c.Biome, slot, true)) { gear += seen[i].Count; seen.RemoveAt(i); break; }
                if (gear != 1) return "storm_gear=" + gear;
            }
            for (int i = 0; i < seen.Count; i++)
            {
                int most = CountIn(max, seen[i].TypeId);
                if (most == 0) return "unexpected_item:" + seen[i].TypeId + "x" + seen[i].Count;
                if (seen[i].Count > most) return "too_many:" + seen[i].TypeId + "=" + seen[i].Count + ">" + most;
            }
            for (int i = 0; i < min.Count; i++)
            {
                int got = CountIn(seen, min[i].TypeId);
                if (got < min[i].Count) return "too_few:" + min[i].TypeId + "=" + got + "<" + min[i].Count;
            }
            return null;
        }

        private static int CountIn(List<BestiaryDrop> drops, int typeId)
        {
            for (int i = 0; i < drops.Count; i++) if (drops[i].TypeId == typeId) return drops[i].Count;
            return 0;
        }

        internal static void Add(List<BestiaryDrop> output, int typeId, int count)
        {
            if (typeId <= 0 || count <= 0) return;
            for (int i = 0; i < output.Count; i++)
            {
                if (output[i].TypeId != typeId) continue;
                output[i] = new BestiaryDrop(typeId, output[i].Count + count);
                return;
            }
            output.Add(new BestiaryDrop(typeId, count));
        }

        #endregion
    }
}
